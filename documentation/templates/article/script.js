// ---------- Éléments de la page ----------
const page = document.getElementById('article-page');
const boutonJaime = document.getElementById('like-btn');
const compteurJaime = document.getElementById('like-count');
const iconeJaime = boutonJaime.querySelector('.like-icon');
const messageJaime = document.getElementById('like-hint');

const blocConnecte = document.getElementById('comments-connected');
const blocVisiteur = document.getElementById('comments-login');
const listeCommentaires = document.getElementById('comment-list');
const compteurCommentaires = document.getElementById('comment-count');
const messageAucun = document.getElementById('no-comments');
const formulaireCommentaire = document.getElementById('comment-form');
const champCommentaire = document.getElementById('comment-text');
const boutonPublier = document.getElementById('comment-submit');
const avatarUtilisateur = document.getElementById('current-avatar');

// Utilisateur connecté ou non (lu dans l'attribut data-connecte de <main>)
const connecte = page.dataset.connecte === 'true';

// ---------- Affichage selon la connexion ----------
blocConnecte.hidden = !connecte;
blocVisiteur.hidden = connecte;

// ---------- Bouton J'aime (un seul par utilisateur, qu'on peut retirer) ----------
boutonJaime.addEventListener('click', () => {
    if (!connecte) {
        messageJaime.hidden = false;
        return;
    }

    // toggle renvoie true si la classe vient d'être ajoutée
    const aime = boutonJaime.classList.toggle('liked');

    compteurJaime.textContent = Number(compteurJaime.textContent) + (aime ? 1 : -1);
    iconeJaime.textContent = aime ? '❤️' : '🤍';
    boutonJaime.setAttribute('aria-pressed', aime);
});

// ---------- Commentaires ----------
function dateCourte() {
    return new Date().toLocaleDateString('fr-FR', { day: 'numeric', month: 'short', year: 'numeric' });
}

function creerCommentaire(texte) {
    const commentaire = document.createElement('article');
    commentaire.className = 'comment';

    commentaire.innerHTML = `
        <img class="avatar-md" src="${avatarUtilisateur.src}" alt="Vous">
        <div class="comment-content">
            <p class="comment-head">
                <span class="comment-author">Vous</span>
                <span class="comment-date">${dateCourte()}</span>
            </p>
            <p class="comment-text"></p>
        </div>`;

    // Le texte vient de l'utilisateur : textContent (et non innerHTML) évite d'injecter du HTML
    commentaire.querySelector('.comment-text').textContent = texte;

    return commentaire;
}

function mettreAJourCommentaires() {
    const nombre = listeCommentaires.children.length;
    compteurCommentaires.textContent = nombre;
    messageAucun.hidden = nombre > 0;
}

// Le bouton « Publier » n'est actif que si le champ n'est pas vide
champCommentaire.addEventListener('input', () => {
    boutonPublier.disabled = champCommentaire.value.trim() === '';
});

formulaireCommentaire.addEventListener('submit', (e) => {
    e.preventDefault();

    const texte = champCommentaire.value.trim();
    if (texte === '') {
        return;
    }

    listeCommentaires.appendChild(creerCommentaire(texte));
    mettreAJourCommentaires();

    champCommentaire.value = '';
    boutonPublier.disabled = true;
});

// ---------- Initialisation ----------
mettreAJourCommentaires();