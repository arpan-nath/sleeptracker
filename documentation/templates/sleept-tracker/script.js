// ---------- Éléments de la page ----------
const formulaire = document.getElementById('sleep-form');
const champDate = document.getElementById('sleep-date');
const champCoucher = document.getElementById('bedtime');
const champLever = document.getElementById('wake-time');
const champNotes = document.getElementById('notes');
const dureeValeur = document.getElementById('duration-value');
const dureeObjectif = document.getElementById('duration-goal');
const boutonsEtoiles = document.querySelectorAll('.star-btn');
const texteQualite = document.getElementById('quality-text');
const erreurQualite = document.getElementById('quality-error');
const messageSucces = document.getElementById('success-message');
const listeHistorique = document.getElementById('history-list');
const compteur = document.getElementById('entry-count');

// ---------- Données de départ ----------
const OBJECTIF_HEURES = 8;
const LIBELLES_QUALITE = ['', 'Très mauvaise', 'Mauvaise', 'Moyenne', 'Bonne', 'Excellente'];

let qualite = 0;
let minuteur = null;

// ---------- Fonctions utilitaires ----------

// Date d'aujourd'hui au format AAAA-MM-JJ, en heure locale
function dateDuJour() {
    const d = new Date();
    const mois = String(d.getMonth() + 1).padStart(2, '0');
    const jour = String(d.getDate()).padStart(2, '0');
    return `${d.getFullYear()}-${mois}-${jour}`;
}

// Durée en heures entre le coucher et le lever (si le lever est avant, c'est le lendemain)
function calculerDuree(coucher, lever) {
    const [heureC, minuteC] = coucher.split(':').map(Number);
    const [heureL, minuteL] = lever.split(':').map(Number);

    const debut = heureC * 60 + minuteC;
    let fin = heureL * 60 + minuteL;
    if (fin <= debut) {
        fin += 24 * 60;
    }
    return Math.round((fin - debut) / 60 * 10) / 10;
}

// "2026-10-26" devient "lundi 26 octobre" (le T00:00:00 évite un décalage d'un jour)
function formaterDate(dateTexte) {
    return new Date(dateTexte + 'T00:00:00').toLocaleDateString('fr-FR', {
        weekday: 'long',
        day: 'numeric',
        month: 'long'
    });
}

function emojiQualite(q) {
    if (q >= 4) return '😴';
    if (q >= 3) return '😐';
    if (q >= 2) return '😕';
    return '😵';
}

// ---------- Mises à jour de l'affichage ----------

function mettreAJourDuree() {
    const duree = calculerDuree(champCoucher.value, champLever.value);
    const ecart = Math.abs(duree - OBJECTIF_HEURES);

    dureeValeur.textContent = `${duree}h`;
    dureeObjectif.classList.remove('goal-ok', 'goal-low', 'goal-warn');

    if (ecart <= 0.5) {
        dureeObjectif.textContent = '✓ Objectif atteint';
        dureeObjectif.classList.add('goal-ok');
    } else if (duree < OBJECTIF_HEURES) {
        dureeObjectif.textContent = `${(OBJECTIF_HEURES - duree).toFixed(1)}h de moins que l’objectif`;
        dureeObjectif.classList.add(duree < OBJECTIF_HEURES - 1 ? 'goal-low' : 'goal-warn');
    } else {
        dureeObjectif.textContent = `${(duree - OBJECTIF_HEURES).toFixed(1)}h de plus que l’objectif`;
        dureeObjectif.classList.add('goal-warn');
    }
}

function afficherQualite() {
    boutonsEtoiles.forEach((bouton) => {
        bouton.classList.toggle('selected', Number(bouton.dataset.value) <= qualite);
    });
    texteQualite.textContent = LIBELLES_QUALITE[qualite];
    texteQualite.hidden = qualite === 0;
    erreurQualite.hidden = qualite !== 0;
}

function mettreAJourCompteur() {
    const n = listeHistorique.children.length;
    compteur.textContent = `${n} nuit${n !== 1 ? 's' : ''}`;
}

// Construit la carte HTML d'une nuit
function creerCarte(entree) {
    const carte = document.createElement('article');
    carte.className = 'entry';

    let etoiles = '';
    for (let i = 1; i <= 5; i++) {
        etoiles += `<span class="${i <= entree.qualite ? 'on' : ''}">★</span>`;
    }

    carte.innerHTML = `
        <div class="entry-row">
            <div class="entry-main">
                <span class="entry-emoji">${emojiQualite(entree.qualite)}</span>
                <div>
                    <p class="entry-date">${formaterDate(entree.date)}</p>
                    <p class="entry-times">${entree.coucher} → ${entree.lever}</p>
                </div>
            </div>
            <div class="entry-side">
                <p class="entry-duration">${entree.duree}h</p>
                <div class="entry-stars" aria-label="Qualité : ${entree.qualite} sur 5">${etoiles}</div>
            </div>
        </div>`;

    // Les notes viennent de l'utilisateur : on les ajoute avec textContent (pas innerHTML)
    if (entree.notes) {
        const notes = document.createElement('p');
        notes.className = 'entry-notes';
        notes.textContent = `“${entree.notes}”`;
        carte.appendChild(notes);
    }

    return carte;
}

// ---------- Événements ----------

// Durée recalculée à chaque changement d'heure
champCoucher.addEventListener('input', mettreAJourDuree);
champLever.addEventListener('input', mettreAJourDuree);

// Choix de la qualité
boutonsEtoiles.forEach((bouton) => {
    bouton.addEventListener('click', () => {
        qualite = Number(bouton.dataset.value);
        afficherQualite();
    });
});

// Envoi du formulaire
formulaire.addEventListener('submit', (e) => {
    e.preventDefault();

    if (qualite === 0) {
        return;
    }

    const entree = {
        date: champDate.value,
        coucher: champCoucher.value,
        lever: champLever.value,
        duree: calculerDuree(champCoucher.value, champLever.value),
        qualite: qualite,
        notes: champNotes.value.trim()
    };

    listeHistorique.prepend(creerCarte(entree));
    mettreAJourCompteur();
    champNotes.value = '';

    messageSucces.hidden = false;
    clearTimeout(minuteur);
    minuteur = setTimeout(() => {
        messageSucces.hidden = true;
    }, 3000);
});

// ---------- Initialisation ----------
champDate.value = dateDuJour();
champDate.max = dateDuJour();
mettreAJourDuree();
afficherQualite();
mettreAJourCompteur();