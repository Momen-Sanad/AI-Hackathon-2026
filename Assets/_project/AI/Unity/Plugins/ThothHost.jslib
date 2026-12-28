// The page puts window.ThothHost there before it starts the game (see Website/CONTRACT.md). Without it the game runs without saves.
mergeInto(LibraryManager.library, {
    ThothHostIsThere: function () {
        return window.ThothHost ? 1 : 0;
    },

    ThothHostLoadState: function () {
        var state = "";
        try {
            state = String((window.ThothHost && window.ThothHost.loadState && window.ThothHost.loadState()) || "");
        } catch (exception) {
            console.warn("ThothHost.loadState failed", exception);
        }
        var size = lengthBytesUTF8(state) + 1;
        var pointer = _malloc(size);
        stringToUTF8(state, pointer, size);
        return pointer;
    },

    ThothHostSave: function (statePointer, summaryPointer) {
        // Read at once: the memory belongs to the game again when this returns.
        var state = UTF8ToString(statePointer);
        var summary = UTF8ToString(summaryPointer);
        try {
            if (window.ThothHost && window.ThothHost.save) window.ThothHost.save(state, summary);
        } catch (exception) {
            console.warn("ThothHost.save failed", exception);
        }
    },

    ThothHostReady: function () {
        try {
            if (window.ThothHost && window.ThothHost.ready) window.ThothHost.ready();
        } catch (exception) {
            console.warn("ThothHost.ready failed", exception);
        }
    },

    ThothHostLeave: function () {
        try {
            if (window.ThothHost && window.ThothHost.leave) window.ThothHost.leave();
        } catch (exception) {
            console.warn("ThothHost.leave failed", exception);
        }
    }
});
