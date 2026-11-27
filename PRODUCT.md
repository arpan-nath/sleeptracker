# SleepTrack

<!-- impeccable:product-schema 1 -->

## Platform

web

## Users

Les utilisateurs connectés suivent leur sommeil et leurs habitudes, consultent leurs scores et utilisent des crédits pour leurs rapports. Les visiteurs consultent le contenu public. Les administrateurs disposent de rôles dédiés.

## Product Purpose

Projet de session Applications Web 3 : permettre le suivi du sommeil, l’observation des tendances et la génération de rapports, sans présenter les scores comme un diagnostic médical.

## Capabilities and Constraints

Un seul projet backend .NET 10, séparé par dossiers. Les services et DTO sont réutilisés par Razor et les futurs contrôleurs API pour React. Le forfait initial est de 30 crédits pour 10 USD ; un rapport premium coûte 1 crédit. Seul un webhook Stripe signé et vérifié attribue les crédits achetés. L’intégration actuelle est limitée au mode test.

## Brand Commitments

Nom d’interface SleepTrack, français par défaut, anglais et espagnol disponibles. Conserver le système partagé et les pages de référence indiqués dans AGENTS.md.

## Evidence on Hand

Cahier des charges dans `documentation/cahier-des-charges/`, diagrammes dans `documentation/diagramme-uml/`, maquettes et templates dans `documentation/`. Le plan de la page crédits a été validé : solde réel, achat Stripe et historique, états vide/erreur, clair/sombre et trois langues.

## Accessibility & Inclusion

WCAG 2.1 AA, navigation au clavier, mise en page mobile, aucun défilement horizontal de page. États de paiement fondés sur les données vérifiées en base.
