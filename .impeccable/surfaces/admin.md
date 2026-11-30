# Administration — /Admin

Mode : Operate. Build code-first, extension du système dashboard/crédits existant, sans comp ni nouveaux assets.

Plan explicitement confirmé par David : barre latérale « Vue d’ensemble » (retour tableau de bord retiré par la séparation explicitement demandée en #70) ; trois indicateurs réels, FR/EN/ES, deux thèmes, 375 et 1280 px. Aucun CRUD dans #37.

THESIS : vérifier rapidement les trois totaux d’activité avec un accès limité aux cinq rôles administratifs.
OWN-WORLD : tokens partagés SleepTrack, Inter pour contenu et chiffres tabulaires, Fraunces pour h1, fond et cartes identiques au dashboard.
STORY : navigation administrative, titre et portée temporelle, comptes présents, rapports enregistrés, crédits achetés confirmés. Aucune prétention d’historique des comptes supprimés.
FIRST VIEWPORT : sidebar à gauche sur ordinateur ; navigation empilée avant le titre sur mobile. Trois cartes sur ordinateur, une colonne sur mobile, valeurs réelles y compris zéro.
FORM : seed: none (pinned) — plan explicitement confirmé par David (sidebar et trois indicateurs dans le système dashboard existant). _AdminLayout imbriqué dans _Layout pour conserver header/footer et un main unique. Bootstrap et tokens existants, pas de dépendance JS ajoutée.
QUALITY BAR : cohérence avec Dashboard et Credits, WCAG AA, focus marque, aucun overflow à 375/1280 en FR/EN/ES clair/sombre. Refus utilisateur ordinaire et accès des cinq rôles vérifiés par vrais cookies Identity dans les tests HTTP.

Captures : .impeccable/review/admin. Aperçu Razor avec données fictives (124/86/390) pour rendu ; tests SQLite indépendants pour calculs et autorisations. Pas de validation manuelle sur SQL Server annoncée.

#70 : comptes administratifs séparés des usagers ; header/footer sans fonctions usager, logo vers /Admin, menu personnel limité à la sécurité du compte et à la déconnexion. Permissions spécialisées conservées.
