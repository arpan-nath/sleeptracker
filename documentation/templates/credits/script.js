const formulaireAchat = document.getElementById('checkout-form');
const boutonAcheter = document.getElementById('btn-buy');
const messageSucces = document.getElementById('message-succes');
const messageAnnule = document.getElementById('message-annule');

// ---------- Retour de Stripe ----------
// Stripe ramène l'utilisateur sur la page avec ?paiement=succes ou ?paiement=annule
const retour = new URLSearchParams(window.location.search).get('paiement');
messageSucces.hidden = retour !== 'succes';
messageAnnule.hidden = retour !== 'annule';

// ---------- Achat : simulation de la redirection vers Stripe Checkout ----------
formulaireAchat.addEventListener('submit', (e) => {
    e.preventDefault();

    boutonAcheter.disabled = true;
    boutonAcheter.textContent = 'Redirection vers Stripe…';

    // Dans le template, rien ne se passe ensuite : on remet le bouton après 3 secondes
    setTimeout(() => {
        boutonAcheter.disabled = false;
        boutonAcheter.textContent = 'Acheter 30 crédits';
    }, 3000);
});