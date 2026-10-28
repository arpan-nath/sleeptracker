// ---------- Éléments de la page ----------
const boutonNouvelle = document.getElementById('toggle-form');
const boutonAnnuler = document.getElementById('cancel-form');
const sectionFormulaire = document.getElementById('post-form-section');

const boutonsType = document.querySelectorAll('.type-filter');
const boutonsFiltre = document.querySelectorAll('.tag-filter');
const cartes = document.querySelectorAll('.post-card');
const boutonsJaime = document.querySelectorAll('.like-btn');

let typeChoisi = 'Tous';
let tagChoisi = 'Tous';

// ---------- Formulaire de publication ----------
boutonNouvelle.addEventListener('click', () => {
    sectionFormulaire.hidden = !sectionFormulaire.hidden;
});

boutonAnnuler.addEventListener('click', () => {
    sectionFormulaire.hidden = true;
});

// ---------- Filtres (type ET tag combinés) ----------
function appliquerFiltres() {
    cartes.forEach((carte) => {
        const tagsDeLaCarte = carte.dataset.tags.split(',');

        const bonType = typeChoisi === 'Tous' || carte.dataset.type === typeChoisi;
        const bonTag = tagChoisi === 'Tous' || tagsDeLaCarte.includes(tagChoisi);

        carte.hidden = !(bonType && bonTag);
    });
}

boutonsType.forEach((bouton) => {
    bouton.addEventListener('click', () => {
        typeChoisi = bouton.dataset.type;

        boutonsType.forEach((b) => b.classList.remove('active'));
        bouton.classList.add('active');

        appliquerFiltres();
    });
});

boutonsFiltre.forEach((bouton) => {
    bouton.addEventListener('click', () => {
        tagChoisi = bouton.dataset.tag;

        boutonsFiltre.forEach((b) => b.classList.remove('active'));
        bouton.classList.add('active');

        appliquerFiltres();
    });
});

// ---------- Bouton J'aime (un seul J'aime par utilisateur, qu'on peut retirer) ----------
boutonsJaime.forEach((bouton) => {
    bouton.addEventListener('click', () => {
        const compteur = bouton.querySelector('.like-count');
        const icone = bouton.querySelector('.like-icon');

        // toggle renvoie true si la classe vient d'être ajoutée
        const aime = bouton.classList.toggle('liked');

        compteur.textContent = Number(compteur.textContent) + (aime ? 1 : -1);
        icone.textContent = aime ? '❤️' : '🤍';
        bouton.setAttribute('aria-pressed', aime);
    });
});