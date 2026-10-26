const cartesPack = document.querySelectorAll('.pack-card');
const texteSelection = document.getElementById('summary-text');
const boutonAcheter = document.getElementById('btn-buy');
const fenetrePaiement = document.getElementById('checkout-modal');
const boutonFermer = document.getElementById('close-modal');
const formulairePaiement = document.getElementById('checkout-form');
const modalCredits = document.getElementById('modal-credits');
const modalPrix = document.getElementById('modal-price');
const solde = document.getElementById('balance');
const messageSucces = document.getElementById('success-message');

// Pack choisi au départ : celui qui a la classe "selected" dans le HTML
let packChoisi = document.querySelector('.pack-card.selected');

// Met à jour la barre de sélection et la fenêtre de paiement
function mettreAJourSelection() {
    const credits = packChoisi.dataset.credits;
    const prix = packChoisi.dataset.price;

    texteSelection.textContent = `${credits} crédits pour ${prix}`;
    modalCredits.textContent = credits;
    modalPrix.textContent = prix;
}

// Choix d'un pack
cartesPack.forEach((carte) => {
    carte.addEventListener('click', () => {
        cartesPack.forEach((c) => c.classList.remove('selected'));
        carte.classList.add('selected');
        packChoisi = carte;
        mettreAJourSelection();
    });
});

// Fenêtre de paiement
function ouvrirPaiement() {
    fenetrePaiement.hidden = false;
}

function fermerPaiement() {
    fenetrePaiement.hidden = true;
    formulairePaiement.reset();
}

boutonAcheter.addEventListener('click', ouvrirPaiement);
boutonFermer.addEventListener('click', fermerPaiement);

// Clic sur le fond sombre : on ferme
fenetrePaiement.addEventListener('click', (e) => {
    if (e.target === fenetrePaiement) {
        fermerPaiement();
    }
});

// Touche Échap : on ferme
document.addEventListener('keydown', (e) => {
    if (e.key === 'Escape' && !fenetrePaiement.hidden) {
        fermerPaiement();
    }
});

// Envoi du formulaire (simulation)
formulairePaiement.addEventListener('submit', (e) => {
    e.preventDefault();

    const credits = Number(packChoisi.dataset.credits);
    solde.textContent = Number(solde.textContent) + credits;

    messageSucces.textContent = `${credits} crédits ont été ajoutés à votre compte.`;
    messageSucces.hidden = false;

    fermerPaiement();
});

mettreAJourSelection();