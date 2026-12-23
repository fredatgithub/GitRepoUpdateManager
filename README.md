# Git Repo Update Manager

Application WPF permettant de gérer les dépôts GitHub accessibles avec un jeton personnel.

## Utilisation

1. Dans l’onglet **GitHub**, saisissez un jeton d’accès personnel et cliquez sur **Enregistrer le jeton et charger les dépôts**. Le jeton doit autoriser la lecture des dépôts que vous souhaitez gérer.
2. Dans l’onglet **Dépôts**, choisissez le dossier racine. Les dépôts sont rangés dans un sous-dossier par propriétaire, puis par nom.
3. Cochez les dépôts dans **À cloner** ou **À mettre à jour**, puis lancez l’action correspondante. Git doit être installé et accessible dans le `PATH`.

Le jeton est chiffré avec DPAPI pour le compte Windows courant dans `tokent.txt`, à côté de l’application. Le chemin, la liste des dépôts ainsi que la taille, la position et l’état de la fenêtre sont enregistrés dans `repositories.xml` à la fermeture, puis restaurés au prochain démarrage. Si un jeton est disponible, la liste est également actualisée depuis GitHub au démarrage.
