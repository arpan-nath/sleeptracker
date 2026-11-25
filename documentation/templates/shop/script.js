// ---------- Éléments de la page ----------
const page = document.getElementById('shop-page');
const boutonsFiltre = document.querySelectorAll('.filter-btn');
const menuTri = document.getElementById('sort-select');
const grille = document.getElementById('product-grid');
const messageVide = document.getElementById('empty-message');
const messageTemporaire = document.getElementById('toast');

const dialogue = document.getElementById('comments-dialog');
const titreDialogue = document.getElementById('dialog-title');
const boutonFermer = document.getElementById('close-dialog');
const blocConnecte = document.getElementById('dialog-connected');
const blocVisiteur = document.getElementById('dialog-login');
const listeCommentaires = document.getElementById('dialog-list');
const messageAucun = document.getElementById('dialog-empty');
const formulaireCommentaire = document.getElementById('comment-form');
const champCommentaire = document.getElementById('comment-text');
const boutonPublier = document.getElementById('comment-submit');
const avatarUtilisateur = document.getElementById('current-avatar');

// Les cartes dans leur ordre d'origine (celui de DisplayOrder, écrit dans le HTML)
const cartes = Array.from(document.querySelectorAll('.product-card'));

const IMAGE_SECOURS = 'https://images.unsplash.com/photo-1555041469-a586c61ea9bc?w=500&h=400&fit=crop&auto=format';

// Utilisateur connecté ou non (lu dans l'attribut data-connecte de <main>)
const connecte = page.dataset.connecte === 'true';

let categorieChoisie = 'Tous';
let carteActive = null;      // le produit dont on affiche les commentaires
let minuteurMessage = null;

// ---------- Message temporaire ----------
function afficherMessage(texte) {
    messageTemporaire.textContent = texte;
    messageTemporaire.hidden = false;
    clearTimeout(minuteurMessage);
    minuteurMessage = setTimeout(() => {
        messageTemporaire.hidden = true;
    }, 3000);
}

// ---------- Tri et filtre ----------
function afficherProduits() {
    // 1. Tri, sur une copie. Par défaut : selon data-order (DisplayOrder)
    const triees = [...cartes];

    if (menuTri.value === 'price-asc') {
        triees.sort((a, b) => Number(a.dataset.price) - Number(b.dataset.price));
    } else if (menuTri.value === 'price-desc') {
        triees.sort((a, b) => Number(b.dataset.price) - Number(a.dataset.price));
    } else if (menuTri.value === 'rating') {
        triees.sort((a, b) => Number(b.dataset.rating) - Number(a.dataset.rating));
    } else {
        triees.sort((a, b) => Number(a.dataset.order) - Number(b.dataset.order));
    }

    // 2. On replace les cartes dans la grille dans l'ordre trié
    triees.forEach((carte) => grille.appendChild(carte));

    // 3. Filtre par catégorie
    let visibles = 0;
    cartes.forEach((carte) => {
        const cachee = categorieChoisie !== 'Tous' && carte.dataset.category !== categorieChoisie;
        carte.hidden = cachee;
        if (!cachee) {
            visibles++;
        }
    });

    // 4. Message si aucun produit
    messageVide.hidden = visibles > 0;
}

boutonsFiltre.forEach((bouton) => {
    bouton.addEventListener('click', () => {
        categorieChoisie = bouton.dataset.category;

        boutonsFiltre.forEach((b) => b.classList.remove('active'));
        bouton.classList.add('active');

        afficherProduits();
    });
});

menuTri.addEventListener('change', afficherProduits);

// ---------- Commentaires : fonctions ----------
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

// Les commentaires d'un produit sont stockés dans le bloc caché de sa carte
function blocCommentaires(carte) {
    return carte.querySelector('.card-comments');
}

function mettreAJourCompteurCommentaires(carte) {
    const nombre = blocCommentaires(carte).children.length;
    carte.querySelector('.comment-count').textContent = `(${nombre})`;
}

// Copie les commentaires de la carte active dans la fenêtre
function afficherListe() {
    const source = blocCommentaires(carteActive);
    listeCommentaires.replaceChildren(...Array.from(source.children).map((c) => c.cloneNode(true)));
    messageAucun.hidden = source.children.length > 0;
}

function ouvrirCommentaires(carte) {
    carteActive = carte;
    titreDialogue.textContent = carte.querySelector('.product-link').textContent;

    blocConnecte.hidden = !connecte;
    blocVisiteur.hidden = connecte;

    if (connecte) {
        afficherListe();
    }

    dialogue.showModal();
}

// ---------- Boutons J'aime et Commentaires (un seul écouteur sur la grille) ----------
grille.addEventListener('click', (e) => {
    const boutonJaime = e.target.closest('.like-btn');
    const boutonCommentaires = e.target.closest('.comment-btn');

    if (boutonJaime) {
        if (!connecte) {
            afficherMessage('🔒 Connectez-vous pour aimer ce produit.');
            return;
        }

        const compteur = boutonJaime.querySelector('.like-count');
        const icone = boutonJaime.querySelector('.like-icon');

        // toggle renvoie true si la classe vient d'être ajoutée
        const aime = boutonJaime.classList.toggle('liked');

        compteur.textContent = Number(compteur.textContent) + (aime ? 1 : -1);
        icone.textContent = aime ? '❤️' : '🤍';
        boutonJaime.setAttribute('aria-pressed', aime);
    }

    if (boutonCommentaires) {
        ouvrirCommentaires(boutonCommentaires.closest('.product-card'));
    }
});

// ---------- Fenêtre des commentaires ----------
boutonFermer.addEventListener('click', () => dialogue.close());

// Clic sur le fond sombre (en dehors de la fenêtre) : on ferme
dialogue.addEventListener('click', (e) => {
    if (e.target === dialogue) {
        dialogue.close();
    }
});

// À la fermeture (bouton, fond ou touche Échap) : on vide le champ
dialogue.addEventListener('close', () => {
    champCommentaire.value = '';
    boutonPublier.disabled = true;
});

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

    blocCommentaires(carteActive).appendChild(creerCommentaire(texte));
    mettreAJourCompteurCommentaires(carteActive);
    afficherListe();

    champCommentaire.value = '';
    boutonPublier.disabled = true;
});

// ---------- Image de secours si une photo ne se charge pas ----------
document.querySelectorAll('.product-image img').forEach((img) => {
    img.addEventListener('error', () => {
        img.src = IMAGE_SECOURS;
    }, { once: true });

    // Cas où l'erreur s'est produite avant que le script soit chargé
    if (img.complete && img.naturalWidth === 0) {
        img.src = IMAGE_SECOURS;
    }
});

// ---------- Initialisation ----------
cartes.forEach((carte) => {
    mettreAJourCompteurCommentaires(carte);

    // Un visiteur ne voit pas le nombre de commentaires
    carte.querySelector('.comment-count').hidden = !connecte;
});

afficherProduits();