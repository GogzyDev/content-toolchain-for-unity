// Content Toolchain: saves the browser's copy of persistentDataPath (where WebGL players keep the content directories
// they downloaded) to IndexedDB, so the next visit reuses it. Unity only does this by itself when the page sets
// autoSyncPersistentDataPath.
mergeInto(LibraryManager.library, {
    ContentToolchain_SyncFileSystem: function () {
        FS.syncfs(false, function (error) {
            if (error) {
                console.warn("Content Toolchain: couldn't save the downloaded content to the browser's storage: " + error);
            }
        });
    }
});
