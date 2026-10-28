// ---------- Éléments de la page ----------
const formulaire = document.getElementById('sleep-form');
const panneauFormulaire = document.getElementById('form-panel');
const titreFormulaire = document.getElementById('form-title');
const champDate = document.getElementById('sleep-date');
const champCoucher = document.getElementById('bedtime');
const champLever = document.getElementById('wake-time');
const champEndormissement = document.getElementById('onset');
const champReveils = document.getElementById('awakenings');
const champNotes = document.getElementById('notes');
const boutonEnvoyer = document.getElementById('submit-btn');
const boutonAnnulerModif = document.getElementById('cancel-edit');

const dureeValeur = document.getElementById('duration-value');
const dureeObjectif = document.getElementById('duration-goal');

const erreurDate = document.getElementById('date-error');
const erreurQualite = document.getElementById('quality-error');
const erreurFraicheur = document.getElementById('refresh-error');
const messageSucces = document.getElementById('success-message');

const listeHistorique = document.getElementById('history-list');
const messageVide = document.getElementById('empty-history');
const compteur = document.getElementById('entry-count');

// ---------- Données de départ ----------
const OBJECTIF_HEURES = 8;

let carteEnEdition = null;   // la carte en cours de modification (null = nouvelle entrée)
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
    if (q >= 8) return '😴';
    if (q >= 6) return '😐';
    if (q >= 4) return '😕';
    return '😵';
}

function texteReveils(n) {
    if (n === 0) return 'Aucun réveil';
    return `${n} réveil${n > 1 ? 's' : ''}`;
}

// ---------- Aperçu de la durée ----------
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

// ---------- Historique ----------

// Lit les données d'une carte (stockées dans ses attributs data-*)
function lireEntree(carte) {
    return {
        date: carte.dataset.date,
        coucher: carte.dataset.bedtime,
        lever: carte.dataset.waketime,
        endormissement: Number(carte.dataset.onset),
        reveils: Number(carte.dataset.awakenings),
        qualite: Number(carte.dataset.quality),
        fraicheur: Number(carte.dataset.refreshment),
        notes: carte.dataset.notes
    };
}

// Construit la carte HTML d'une nuit
function creerCarte(entree) {
    const carte = document.createElement('article');
    carte.className = 'entry';

    carte.dataset.date = entree.date;
    carte.dataset.bedtime = entree.coucher;
    carte.dataset.waketime = entree.lever;
    carte.dataset.onset = entree.endormissement;
    carte.dataset.awakenings = entree.reveils;
    carte.dataset.quality = entree.qualite;
    carte.dataset.refreshment = entree.fraicheur;
    carte.dataset.notes = entree.notes;

    const duree = calculerDuree(entree.coucher, entree.lever);

    carte.innerHTML = `
        <div class="entry-row">
            <div class="entry-main">
                <span class="entry-emoji">${emojiQualite(entree.qualite)}</span>
                <div>
                    <p class="entry-date">${formaterDate(entree.date)}</p>
                    <p class="entry-times">${entree.coucher} → ${entree.lever}</p>
                </div>
            </div>
            <p class="entry-duration">${duree}h</p>
        </div>
        <ul class="entry-stats">
            <li>⏱️ Endormissement : ${entree.endormissement} min</li>
            <li>🔔 ${texteReveils(entree.reveils)}</li>
            <li>⭐ Qualité : ${entree.qualite}/10</li>
            <li>☀️ Sensation : ${entree.fraicheur}/10</li>
        </ul>
        ${entree.notes ? '<p class="entry-notes"></p>' : ''}
        <div class="entry-actions">
            <button type="button" class="entry-btn" data-action="edit">Modifier</button>
            <button type="button" class="entry-btn entry-btn-danger" data-action="delete">Supprimer</button>
        </div>`;

    // Les notes viennent de l'utilisateur : textContent (et non innerHTML) évite d'injecter du HTML
    if (entree.notes) {
        carte.querySelector('.entry-notes').textContent = `“${entree.notes}”`;
    }

    return carte;
}

// Classe les cartes de la plus récente à la plus ancienne (les dates AAAA-MM-JJ se comparent comme du texte)
function trierHistorique() {
    Array.from(listeHistorique.children)
        .sort((a, b) => b.dataset.date.localeCompare(a.dataset.date))
        .forEach((carte) => listeHistorique.appendChild(carte));
}

function mettreAJourCompteur() {
    const n = listeHistorique.children.length;
    compteur.textContent = `${n} nuit${n > 1 ? 's' : ''}`;
    messageVide.hidden = n > 0;
}

// Une seule entrée par date (on ignore la carte en cours de modification)
function dateDejaUtilisee(date) {
    return Array.from(listeHistorique.children).some(
        (carte) => carte !== carteEnEdition && carte.dataset.date === date
    );
}

function afficherSucces(texte) {
    messageSucces.textContent = texte;
    messageSucces.hidden = false;
    clearTimeout(minuteur);
    minuteur = setTimeout(() => {
        messageSucces.hidden = true;
    }, 3000);
}

function cacherErreurs() {
    erreurDate.hidden = true;
    erreurQualite.hidden = true;
    erreurFraicheur.hidden = true;
    champDate.removeAttribute('aria-invalid');
}

// ---------- Modification ----------
function commencerModification(carte) {
    const entree = lireEntree(carte);
    carteEnEdition = carte;

    champDate.value = entree.date;
    champCoucher.value = entree.coucher;
    champLever.value = entree.lever;
    champEndormissement.value = entree.endormissement;
    champReveils.value = entree.reveils;
    champNotes.value = entree.notes;

    // Un groupe de boutons radio se règle avec son attribut name
    formulaire.elements['QualityRating'].value = entree.qualite;
    formulaire.elements['RefreshmentRating'].value = entree.fraicheur;

    mettreAJourDuree();
    cacherErreurs();

    titreFormulaire.textContent = '✏️ Modifier l’entrée';
    boutonEnvoyer.textContent = 'Enregistrer les modifications';
    boutonAnnulerModif.hidden = false;
    panneauFormulaire.classList.add('editing');
    panneauFormulaire.scrollIntoView({ behavior: 'smooth', block: 'start' });
}

function terminerModification() {
    carteEnEdition = null;
    titreFormulaire.textContent = '✨ Nouvelle entrée';
    boutonEnvoyer.textContent = 'Enregistrer cette nuit';
    boutonAnnulerModif.hidden = true;
    panneauFormulaire.classList.remove('editing');
}

function reinitialiserFormulaire() {
    formulaire.reset();
    champDate.value = dateDuJour();
    terminerModification();
    cacherErreurs();
    mettreAJourDuree();
}

// ---------- Suppression ----------
function supprimerEntree(carte) {
    const dateLisible = formaterDate(carte.dataset.date);

    if (!confirm(`Supprimer l’entrée du ${dateLisible} ? Cette action est définitive.`)) {
        return;
    }

    // Si on supprimait la carte qu'on était en train de modifier, on vide le formulaire
    if (carte === carteEnEdition) {
        reinitialiserFormulaire();
    }

    carte.remove();
    mettreAJourCompteur();
    afficherSucces('🗑️ Entrée supprimée.');
}

// ---------- Événements ----------

// Durée recalculée à chaque changement d'heure
champCoucher.addEventListener('input', mettreAJourDuree);
champLever.addEventListener('input', mettreAJourDuree);

// Les messages d'erreur disparaissent quand l'utilisateur corrige
champDate.addEventListener('input', () => {
    erreurDate.hidden = true;
    champDate.removeAttribute('aria-invalid');
});
formulaire.addEventListener('change', (e) => {
    if (e.target.name === 'QualityRating') erreurQualite.hidden = true;
    if (e.target.name === 'RefreshmentRating') erreurFraicheur.hidden = true;
});

// Boutons Modifier et Supprimer de chaque carte (un seul écouteur sur la liste,
// ce qui fonctionne aussi pour les cartes ajoutées plus tard)
listeHistorique.addEventListener('click', (e) => {
    const bouton = e.target.closest('[data-action]');
    if (!bouton) {
        return;
    }

    const carte = bouton.closest('.entry');
    if (bouton.dataset.action === 'edit') {
        commencerModification(carte);
    } else if (bouton.dataset.action === 'delete') {
        supprimerEntree(carte);
    }
});

boutonAnnulerModif.addEventListener('click', reinitialiserFormulaire);

// Envoi du formulaire (ajout ou modification)
formulaire.addEventListener('submit', (e) => {
    e.preventDefault();

    // Un groupe de radios sans choix renvoie '' (donc 0 une fois converti en nombre)
    const qualite = Number(formulaire.elements['QualityRating'].value);
    const fraicheur = Number(formulaire.elements['RefreshmentRating'].value);
    const dateExiste = dateDejaUtilisee(champDate.value);

    erreurQualite.hidden = qualite !== 0;
    erreurFraicheur.hidden = fraicheur !== 0;
    erreurDate.hidden = !dateExiste;
    if (dateExiste) {
        champDate.setAttribute('aria-invalid', 'true');
    }

    if (qualite === 0 || fraicheur === 0 || dateExiste) {
        return;
    }

    const entree = {
        date: champDate.value,
        coucher: champCoucher.value,
        lever: champLever.value,
        endormissement: Number(champEndormissement.value),
        reveils: Number(champReveils.value),
        qualite: qualite,
        fraicheur: fraicheur,
        notes: champNotes.value.trim()
    };

    const nouvelleCarte = creerCarte(entree);
    let message;

    if (carteEnEdition) {
        carteEnEdition.replaceWith(nouvelleCarte);
        message = '✅ Entrée modifiée avec succès !';
    } else {
        listeHistorique.appendChild(nouvelleCarte);
        message = '✅ Nuit enregistrée avec succès !';
    }

    trierHistorique();
    mettreAJourCompteur();
    reinitialiserFormulaire();
    afficherSucces(message);
});

// ---------- Initialisation ----------
champDate.max = dateDuJour();
reinitialiserFormulaire();
mettreAJourCompteur();