const boutonNouvelle = document.getElementById('toggle-form');
const boutonAnnuler = document.getElementById('cancel-form');
const sectionFormulaire = document.getElementById('post-form-section');
const boutonsFiltre = document.querySelectorAll('.tag-filter');
const cartes = document.querySelectorAll('.post-card');

boutonNouvelle.addEventListener('click', () => {
    sectionFormulaire.hidden = !sectionFormulaire.hidden;
});

boutonAnnuler.addEventListener('click', () => {
    sectionFormulaire.hidden = true;
});

boutonsFiltre.forEach((bouton) => {
    bouton.addEventListener('click', () => {
        const tagChoisi = bouton.dataset.tag;

        // Le bouton actif change de style
        boutonsFiltre.forEach((b) => b.classList.remove('active'));
        bouton.classList.add('active');

        // On affiche ou cache chaque carte selon ses tags
        cartes.forEach((carte) => {
            const tagsDeLaCarte = carte.dataset.tags.split(',');
            carte.hidden = tagChoisi !== 'Tous' && !tagsDeLaCarte.includes(tagChoisi);
        });
    });
});