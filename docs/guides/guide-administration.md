# Guide d'administration

Ce guide s'adresse aux personnes qui ont le rôle **Administration**. Les autres tâches sont décrites dans le [guide d'utilisation](guide-utilisation.md).

## Gérer les comptes

Les comptes s'ouvrent à partir du menu du profil, en haut à droite.

| Tâche | Étapes |
| --- | --- |
| Ajouter une personne | Entrer son courriel de travail, son nom et son rôle, puis cliquer sur **Ajouter**. Elle se connecte ensuite avec son compte Microsoft |
| Changer un rôle | Choisir la personne, puis son nouveau rôle. Le changement s'applique dès sa prochaine action |
| Retirer un accès | Choisir la personne, puis désactiver son compte. Son nom reste dans l'historique des reçus |

Il doit toujours rester au moins un compte d'administration actif. Une personne ne peut pas changer son propre rôle.

Quand une personne quitte l'organisme, désactiver aussi son compte dans l'application.

## Gérer la grille de prix

Tous les prix sont au kilo.

### Ajouter un article

1. Ouvrir **Grilles de prix**, puis **+ Ajouter un article**.
2. Entrer le nom, la catégorie, le code Business Central et la classe de qualité.
3. Enregistrer, puis ajouter le prix dans la page qui s'ouvre.

### Changer un prix

1. Cliquer sur **Prix** à côté de l'article, puis sur **+ Ajouter un prix**.
2. Entrer le prix, sa date d'entrée en vigueur et sa source, par exemple la liste de prix annuelle.

Un don utilise le prix en vigueur à sa date de réception. Un nouveau prix ne change pas les dons déjà calculés. Pour corriger une erreur, supprimer le prix, puis en ajouter un autre à la même date.

L'accueil affiche un rappel quand aucun prix n'a changé depuis plus de 6 mois.

### Retirer un article

Cliquer sur **Modifier**, puis sur **Retirer de la grille**. Les imports qui utilisent cet article sont ensuite refusés. Les dons déjà calculés sont conservés.

## Changer les pourcentages de qualité

| Classe | Signification | Pourcentage |
| --- | --- | --- |
| A | Très bon | 100 %, fixe |
| B | Bon | 50 % par défaut, de 50 % à 75 % |
| C | Plus bon | 0 %, fixe |

Seule la classe B se modifie, avec **Modifier** dans la section **Classes de qualité**. Le changement s'applique aux prochains dons.

## Renseignements imprimés sur les reçus

Le nom légal, l'adresse, le numéro d'enregistrement et le nom de la personne signataire se règlent à la création de l'installateur (voir [deployment.md](../hosting/deployment.md)). Tant qu'il en manque un, aucun reçu ne peut être émis.
