# Candidatures des rédacteurs (#41)

## Parcours et autorisations

Un membre connecté dépose sa motivation (1 à 5000 caractères) et un CV PDF depuis `/WriterApplications`, accessible dans le menu du compte. Il retrouve ensuite le statut de sa candidature et le motif éventuel de refus. Une seule candidature par compte : le renouvellement après refus reste hors périmètre (#51).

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
