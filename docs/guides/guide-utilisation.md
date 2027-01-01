# Guide d'utilisation

Ce guide décrit les tâches courantes dans l'application de reçus de Moisson Montréal. La gestion des comptes et des prix est décrite dans le [guide d'administration](guide-administration.md).

## Se connecter

1. Ouvrir **Moisson Montréal - Reçus dons** dans le menu Démarrer.
2. Cliquer sur **Se connecter avec Microsoft**.
3. Choisir le compte professionnel dans la page du navigateur, puis revenir à l'application.

Si l'accès est refusé, le compte n'a pas encore été ajouté à l'application. Une personne de l'administration doit l'ajouter.

L'application a besoin d'une connexion Internet.

## Qui fait quoi

| Tâche | Philanthropie | Direction de l'approvisionnement | Finances | Direction générale | Administration |
| --- | :---: | :---: | :---: | :---: | :---: |
| Ajouter un don et préparer le reçu | ✓ | | | | ✓ |
| Ajouter ou modifier un donateur | ✓ | | | | ✓ |
| Première approbation | | ✓ | | | ✓ |
| Deuxième approbation | | | ✓ | | ✓ |
| Troisième approbation | | | | ✓ | ✓ |
| Émettre, annuler ou remplacer un reçu | ✓ | | | | ✓ |
| Consulter les dons et les reçus | ✓ | ✓ | ✓ | ✓ | ✓ |
| Exporter vers Excel | | | ✓ | | ✓ |

La personne qui a saisi, corrigé ou soumis un don ne peut pas l'approuver.

## Étapes d'un reçu

| Statut affiché | Signification | Étape suivante |
| --- | --- | --- |
| Brouillon | Le don est saisi | Vérifier, puis soumettre |
| À corriger | Des modifications ont été demandées | Corriger, puis soumettre de nouveau |
| En révision | Une approbation est attendue | Approuver ou demander des modifications |
| Approuvé | Les trois approbations sont faites | Émettre le reçu |
| Terminé | Le reçu a son numéro officiel | Télécharger le PDF |
| Annulé | Le reçu n'est plus valide | Aucune |

## Philanthropie

### Ajouter un donateur

1. Ouvrir **Donateurs**, puis **+ Ajouter un donateur**.
2. Remplir les champs marqués d'une étoile. L'adresse complète est imprimée sur le reçu.
3. Entrer le code Business Central du fournisseur. Il est nécessaire pour importer ses dons.
4. Cliquer sur **Enregistrer**.

### Importer un don de Business Central

1. Dans Business Central, exporter les lignes du bon de commande en format Excel (.xlsx).
2. Dans l'application, cliquer sur **+ Nouveau don**, puis sur **Choisir le fichier**.
3. Choisir le donateur, puis entrer le numéro du bon de commande et la date de réception.
4. Si le fichier a des lignes sans qualité, choisir **Bon** ou **Moyen** dans **Lignes sans qualité dans le fichier**.
5. Cliquer sur **Importer** et lire le résultat.
6. Cliquer sur **Préparer le reçu**.

Une ligne en caisses est calculée avec le poids de la colonne « Poids de la ligne ».

| Message | Que faire |
| --- | --- |
| Des articles sont sans association | Les associer dans **Articles à associer**, puis importer de nouveau le même fichier |
| Un article n'a pas de prix à la date du don | Demander à l'administration d'ajouter le prix, puis importer de nouveau |
| Le fichier a déjà été importé | Vérifier qu'il s'agit du bon fichier. Les lignes déjà importées ne sont pas comptées deux fois |

### Saisir un don à la main

1. Cliquer sur **+ Nouveau don**, puis sur **Saisir à la main**.
2. Choisir le donateur et la date de réception.
3. Pour chaque aliment, choisir l'article, le poids en kilos et la classe de qualité.
4. Cliquer sur **Calculer et préparer le reçu**.

### Vérifier, corriger et soumettre

La page **Détail du calcul** montre chaque ligne : poids × prix au kilo × pourcentage de la classe.

- **Corriger** change le poids, la classe ou le pourcentage. Le total est recalculé.
- **Retirer** enlève l'article du reçu.
- **Soumettre pour révision** envoie le don à la première approbation. Les lignes ne peuvent alors plus être changées.

### Émettre le reçu

1. Ouvrir le don approuvé, puis cliquer sur **Aperçu du reçu** pour vérifier les renseignements.
2. Cliquer sur **Émettre le reçu**, puis confirmer. Le numéro officiel est attribué.
3. Cliquer sur **Télécharger le PDF** ou sur **Ouvrir le PDF pour imprimer**, puis envoyer le reçu au donateur. L'application n'envoie pas de courriel.

Le reçu montre seulement le montant. Le détail du calcul reste dans l'application.

### Corriger un reçu déjà émis

Un reçu émis ne change jamais. Ouvrir son aperçu, puis :

- **Annuler et remplacer** annule le reçu et prépare un brouillon avec les mêmes articles. Le nouveau reçu indique le numéro de celui qu'il remplace.
- **Annuler sans remplacer** annule le reçu, par exemple pour un don saisi en double.

Une raison est demandée et reste dans l'historique.

## Direction de l'approvisionnement, finances et direction générale

1. Ouvrir **Accueil**. La liste **À approuver** montre les dons en attente.
2. Cliquer sur **Réviser** et vérifier les lignes, le total et l'historique.
3. Cliquer sur **Approuver**, ou sur **Demander des modifications** en expliquant quoi corriger.

Après une demande de modifications, le don repasse par les trois approbations.

## Finances : retrouver et exporter les reçus

1. Ouvrir **Historique**.
2. Chercher par donateur, numéro de reçu ou bon de commande, ou choisir une période et un statut.
3. Cliquer sur **Exporter vers Excel (CSV)**. Le fichier contient les résultats affichés, avec une ligne par article.

## En cas de problème

| Situation | Que faire |
| --- | --- |
| « La base de données ne répond pas » | Vérifier la connexion Internet, attendre une minute, puis réessayer |
| « Le service de l'application ne répond pas » | Redémarrer l'ordinateur. Si le message revient, communiquer avec l'administration |
| « Une nouvelle version de l'application est requise » | Communiquer avec l'administration |
| « Une autre personne a modifié… » | Recharger la page, puis refaire le changement |
| « La fiche du donateur est incomplète » | Compléter la fiche, puis émettre de nouveau |
| « Les renseignements officiels de l'organisme ne sont pas tous configurés » | Communiquer avec l'administration |
