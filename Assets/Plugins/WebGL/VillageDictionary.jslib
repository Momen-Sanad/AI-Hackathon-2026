mergeInto(LibraryManager.library, {
    VillageDictionaryQuery: function (receiverPointer, requestId, operationPointer, payloadPointer) {
        var receiver = UTF8ToString(receiverPointer);
        var operation = UTF8ToString(operationPointer);
        var payload = UTF8ToString(payloadPointer);
        var finished = false;
        var db;
        var entries;
        var error = "Local storage could not save this change.";

        function finish(message) {
            if (finished) return;
            finished = true;
            if (db) db.close();
            SendMessage(receiver, "OnDictionaryStorageResult", JSON.stringify({
                requestId: requestId,
                error: message || "",
                entries: entries || []
            }));
        }

        try {
            var open = indexedDB.open("egyptian-village-dictionary", 1);
            open.onupgradeneeded = function () {
                open.result.createObjectStore("entries", { keyPath: "id" });
            };
            open.onerror = function () { finish("Browser storage is unavailable."); };
            open.onblocked = function () { finish("Close other open copies of the game and try again."); };
            open.onsuccess = function () {
                db = open.result;
                if (finished) {
                    db.close();
                    return;
                }

                try {
                    var reading = operation === "load";
                    var data = reading ? null : JSON.parse(payload);
                    var transaction = db.transaction("entries", reading ? "readonly" : "readwrite");
                    var store = transaction.objectStore("entries");
                    transaction.oncomplete = function () { finish(); };
                    transaction.onabort = function () {
                        finish(reading ? "Local storage could not load the dictionary." : error);
                    };

                    if (reading) {
                        var read = store.getAll();
                        read.onsuccess = function () { entries = read.result; };
                    } else if (operation === "add") {
                        store.add(data);
                    } else if (operation === "translate") {
                        var lookup = store.get(data.id);
                        lookup.onsuccess = function () {
                            var record = lookup.result;
                            if (!record) {
                                error = "This drawing could not be found.";
                                transaction.abort();
                                return;
                            }
                            record.translation = data.translation;
                            store.put(record);
                        };
                    } else {
                        transaction.abort();
                    }
                } catch (exception) {
                    finish("Browser storage is unavailable.");
                }
            };
        } catch (exception) {
            finish("Browser storage is unavailable.");
        }
    }
});
