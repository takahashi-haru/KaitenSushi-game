// ブラウザ版で、X の投稿画面などを新しいタブで開く。
// ブラウザに止められた場合は、ページの下にリンクを出す（index.html の sushiShowLink）。
mergeInto(LibraryManager.library, {
  SushiOpenTab: function (url) {
    var address = UTF8ToString(url);
    var tab = window.open(address, "_blank");
    if (tab) tab.opener = null;
    else if (window.sushiShowLink) window.sushiShowLink(address);
  }
});
