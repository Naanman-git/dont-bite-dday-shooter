mergeInto(LibraryManager.library, {
  BoothPublishState: function (jsonPtr) {
    try {
      var json = UTF8ToString(jsonPtr);
      if (typeof window === 'undefined') return;
      if (!window.__dontBiteChannel && typeof BroadcastChannel !== 'undefined') {
        window.__dontBiteChannel = new BroadcastChannel('dont-bite-booth');
      }
      if (window.__dontBiteChannel) {
        window.__dontBiteChannel.postMessage(json);
      }
      try {
        window.localStorage.setItem('dont-bite-booth-live', json);
      } catch (e) {}
    } catch (err) {}
  },
  BoothIsBoardMode: function () {
    try {
      if (typeof window === 'undefined' || !window.location) return 0;
      var q = (window.location.search || '').toLowerCase();
      return (q.indexOf('mode=board') >= 0 || q.indexOf('screen=board') >= 0) ? 1 : 0;
    } catch (err) {
      return 0;
    }
  }
});
