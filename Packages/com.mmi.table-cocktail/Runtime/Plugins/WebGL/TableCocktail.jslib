// Retour au menu du lanceur de la table cocktail (build WebGL).
// Le jeu est ouvert dans une iframe du menu : on lui envoie un message.
// Ouvert directement sur http://localhost:3000/games/... : on prévient le serveur du lanceur.
mergeInto(LibraryManager.library, {
  TableCocktail_BackToMenu: function () {
    if (window.parent && window.parent !== window) {
      window.parent.postMessage({ type: 'launcher:quit' }, '*');
      return;
    }
    fetch('/api/quit', { method: 'POST' })
      .then(function (r) { if (r.ok) window.location.href = '/'; })
      .catch(function () {});
  },
});
