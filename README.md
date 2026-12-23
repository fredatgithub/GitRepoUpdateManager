# Git Repo Update Manager

Application WPF permettant de gérer les dépôts GitHub accessibles avec un jeton personnel.

## Utilisation

1. Dans l’onglet **GitHub**, saisissez un jeton d’accès personnel. Cliquez sur **Enregistrer et tester le jeton** pour le chiffrer et vérifier son accès à GitHub ; le bouton devient vert si le test réussit. Cliquez ensuite sur **Charger les dépôts**. Le jeton doit autoriser la lecture des dépôts que vous souhaitez gérer.
2. Dans l’onglet **Dépôts**, choisissez le dossier racine. Les dépôts sont rangés dans un sous-dossier par propriétaire, puis par nom.
3. Cochez les dépôts dans **À cloner** ou **À mettre à jour**, puis lancez l’action correspondante. Git doit être installé et accessible dans le `PATH`.

Le jeton est chiffré avec DPAPI pour le compte Windows courant dans `tokent.txt`, à côté de l’application. La liste des dépôts est mise en cache dans `repositories.json` après chaque chargement réussi et restaurée au démarrage ; son actualisation depuis GitHub se fait uniquement avec le bouton **Charger les dépôts**. Le chemin ainsi que la taille, la position et l’état de la fenêtre sont enregistrés dans `repositories.xml` à la fermeture.
