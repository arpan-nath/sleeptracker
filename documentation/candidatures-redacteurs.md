# Candidatures des rédacteurs (#41)

## Parcours et autorisations

Un membre connecté dépose sa motivation (1 à 5000 caractères) et un CV PDF depuis `/WriterApplications`, accessible dans le menu du compte. Il retrouve ensuite le statut de sa dernière candidature et le motif éventuel de refus.

## Nouvelle candidature après un refus (#65)

Décision #51 du 29 novembre 2026 : après un refus, un membre peut déposer une nouvelle candidature **14 jours** après la décision (`DecidedAt`, en UTC), dans la limite de **5 candidatures par compte**, refusées comprises, et **une seule en attente** à la fois. Les deux valeurs se règlent dans la section `WriterApplications` (`ReapplyDelayDays` de 0 à 365, `MaxApplications` de 1 à 20) ; une valeur hors bornes bloque le démarrage.

Une candidature est refusée, chaque cas avec son propre code de résultat, si le compte n'est pas actif (`Forbidden`), s'il est déjà rédacteur (`AlreadyWriter`), s'il a une candidature en attente (`AlreadySubmitted`), s'il a atteint la limite (`LimitReached`, quel que soit le délai) ou si le dernier refus date de moins de 14 jours (`ReapplyTooSoon`). La base garantit une seule candidature en attente par compte, même pour deux envois simultanés, par un index unique filtré (`IX_WriterApplications_UserId_Pending`, `Status = 'Pending'`) ; l'historique reste indexé sur `UserId`.

La page `/WriterApplications` affiche la dernière candidature, le motif du dernier refus, puis la date (UTC) à partir de laquelle une nouvelle candidature est possible, le formulaire une fois le délai écoulé (avec le nombre de candidatures restantes), ou un message sans formulaire si la limite est atteinte. Côté admin, la fiche indique le rang de la candidature (« Candidature n° 2 de ce compte ») pour situer les refus précédents ; les droits d'examen ne changent pas.

Les refus précédents sont conservés sans CV. L'export « Mes données » contient toutes les candidatures (`writerApplications`, de la plus ancienne à la plus récente), et la suppression du compte les supprime toutes. Retour arrière de la migration : il n'est possible que si chaque compte n'a plus qu'une candidature, puisque l'ancien index unique est recréé.

`/Admin/WriterApplications` présente les candidatures, celles en attente en premier, par pages de 20. Seuls **AdminUtilisateur** et **SuperAdmin** peuvent consulter les CV et accepter ou refuser une candidature. Les autres rôles administratifs n'ont pas ces droits. Un administrateur ne peut pas examiner sa propre candidature. L'acceptation d'un compte suspendu exige sa réactivation préalable.

« Accepter la candidature » ouvre d'abord une page de confirmation (`/Admin/WriterApplications/{id}/accept`, issue #64), comme la suspension d'un compte : elle rappelle que la décision donne le rôle, supprime le CV et ne s'annule pas. L'acceptation attribue `Redacteur` et invalide le cache de connexion Identity par changement du security stamp ; une nouvelle connexion permet de retrouver les nouveaux droits. Le formulaire général de gestion des rôles ne permet pas d'attribuer ce rôle sans candidature acceptée. SuperAdmin peut toujours retirer un rôle Redacteur existant. Le refus exige une raison de 1 à 2000 caractères. Chaque décision est journalisée ; une deuxième décision ne produit pas un second traitement.

## CV privés et conservation

Le PDF est stocké en base, dans `WriterApplications.CvContent` (`varbinary(max)`), jamais dans `wwwroot`. Les DTO, listes et export de compte ne contiennent pas ce binaire. Le téléchargement authentifié `/Admin/WriterApplications/{id}/cv` vérifie aussi le rôle et le statut actif en base ; il utilise une pièce jointe, un nom généré, `no-store`, `nosniff` et une politique CSP sandbox.

La décision, l'attribution éventuelle du rôle, l'audit et la mise à null du PDF sont enregistrés dans **une transaction sérialisable**. Après la décision, le téléchargement répond 404. La suppression du compte candidat supprime également sa candidature et son CV. La suppression du compte de l'examinateur conserve la décision mais anonymise sa référence. L'export de compte contient les métadonnées de candidature, pas le CV.

Aucun délai arbitraire d'expiration n'est ajouté : une candidature en attente reste conservée jusqu'à décision ou suppression du compte. La suppression du binaire concerne la base active, pas l'effacement rétroactif des sauvegardes ; leur rétention reste à gérer au déploiement.

## Limite configurable

Dans `appsettings.json` :

```json
"WriterApplications": {
  "MaxCvSizeMb": 5
}
```

Variable d'environnement équivalente : `WriterApplications__MaxCvSizeMb=5`. Le nombre désigne des unités de 1024 × 1024 octets (5 Mio par défaut). Valeurs autorisées : 1 à 100 ; configuration invalide refusée au démarrage. Redémarrer après changement. L'aide du formulaire et la validation serveur utilisent la même option.

La requête multipart dispose de 128 Kio supplémentaires pour les champs et en-têtes ; le CV lui-même reste soumis à la limite exacte pendant la lecture du flux. Le proxy d'hébergement doit autoriser au moins cette taille totale, sinon il peut refuser le transfert avant l'application. Un dépassement détecté sur Content-Length retourne au formulaire avec une erreur traduite, sans lire le fichier ; la motivation doit alors être ressaisie et le fichier resélectionné.

Extension `.pdf`, signature PDF, structure lisible, au moins une page et absence de chiffrement sont vérifiées avec PdfPig 0.1.16 en parsing strict. Cette validation structurelle n'est pas un antivirus. Référence : [documentation PdfDocument de PdfPig](https://github.com/UglyToad/PdfPig/wiki/PdfDocument).

## Migration et vérification

Migration : `20261129042631_CandidaturesRedacteurs`. Depuis `backend-dotnet/sleeptracker` :

```bash
dotnet ef database update --project sleeptracker
dotnet test --configuration Release
```

La migration ajoute une table avec une contrainte unique sur UserId, un lien candidat en cascade et un lien examinateur nullable sans cascade. Le rôle Redacteur est assuré par le seeder au démarrage.

Les tests couvrent le PDF valide/invalide/trop volumineux, les droits des six rôles, l'antiforgery, le refus motivé, l'acceptation, l'effacement du CV, l'auto-examen interdit, les décisions répétées, la suppression du compte et l'interdiction d'attribution manuelle. La suite complète Release compte 690 tests réussis et 2 tests Mailpit ignorés (692 au total). La migration a été appliquée au SQL Server local et le contrôle EF ne détecte aucun changement du modèle en attente. Les tests ne démontrent pas deux décisions simultanées sur SQL Server.

La revue statique impeccable a vérifié les tokens, les trois ressources FR/EN/ES, les labels et les erreurs reliées. Le contrôle visuel clair/sombre à 375/1280 px et au clavier reste à faire : le navigateur de la session était indisponible. Aucun résultat visuel n'est prétendu. Le compte synthétique de revue est retiré après les vérifications.
