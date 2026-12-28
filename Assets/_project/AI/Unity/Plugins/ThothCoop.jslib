// Two players. The page puts window.ThothCoop there before it starts the game, and only for a game of two (see Website/COOP.md).
mergeInto(LibraryManager.library, {
    ThothCoopIsThere: function () {
        return window.ThothCoop ? 1 : 0;
    },

    ThothCoopIsHost: function () {
        try {
            return window.ThothCoop && window.ThothCoop.isHost && window.ThothCoop.isHost() ? 1 : 0;
        } catch (exception) {
            console.warn("ThothCoop.isHost failed", exception);
            return 0;
        }
    },

    // The oldest waiting message, or "" when there is none. The game asks; the page never calls the game.
    ThothCoopNext: function () {
        var message = "";
        try {
            message = String((window.ThothCoop && window.ThothCoop.next && window.ThothCoop.next()) || "");
        } catch (exception) {
            console.warn("ThothCoop.next failed", exception);
        }
        var size = lengthBytesUTF8(message) + 1;
        var pointer = _malloc(size);
        stringToUTF8(message, pointer, size);
        return pointer;
    },

    ThothCoopSend: function (messagePointer) {
        var message = UTF8ToString(messagePointer);
        try {
            if (window.ThothCoop && window.ThothCoop.send) window.ThothCoop.send(message);
        } catch (exception) {
            console.warn("ThothCoop.send failed", exception);
        }
    }
});
