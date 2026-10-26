// ---------- Éléments de la page ----------
const boutonsFiltre = document.querySelectorAll('.filter-btn');
const menuTri = document.getElementById('sort-select');
const grille = document.getElementById('product-grid');
const messageVide = document.getElementById('empty-message');

// Les cartes dans leur ordre d'origine (celui du HTML)
const cartes = Array.from(document.querySelectorAll('.product-card'));

const IMAGE_SECOURS = 'https://images.unsplash.com/photo-1555041469-a586c61ea9bc?w=500&h=400&fit=crop&auto=format';

let categorieChoisie = 'Tous';

// ---------- Affichage ----------
function afficherProduits() {
    // 1. Tri, sur une copie pour garder l'ordre d'origine intact
    const triees = [...cartes];

    if (menuTri.value === 'price-asc') {
        triees.sort((a, b) => Number(a.dataset.price) - Number(b.dataset.price));
    } else if (menuTri.value === 'price-desc') {
        triees.sort((a, b) => Number(b.dataset.price) - Number(a.dataset.price));
    } else if (menuTri.value === 'rating') {
        triees.sort((a, b) => Number(b.dataset.rating) - Number(a.dataset.rating));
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

// ---------- Événements ----------
boutonsFiltre.forEach((bouton) => {
    bouton.addEventListener('click', () => {
        categorieChoisie = bouton.dataset.category;

        boutonsFiltre.forEach((b) => b.classList.remove('active'));
        bouton.classList.add('active');

        afficherProduits();
    });
});

menuTri.addEventListener('change', afficherProduits);

// Image de secours si une photo ne se charge pas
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
afficherProduits();