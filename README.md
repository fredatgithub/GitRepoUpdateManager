# Git Repo Update Manager

Application WPF permettant de gérer les dépôts GitHub accessibles avec un jeton personnel.

## Utilisation

1. Dans l’onglet **GitHub**, saisissez un jeton d’accès personnel. Cliquez sur **Enregistrer et tester le jeton** pour le chiffrer et vérifier son accès à GitHub ; le bouton devient vert si le test réussit. Cliquez ensuite sur **Charger les dépôts**. Le jeton doit autoriser la lecture des dépôts que vous souhaitez gérer.
2. Dans l’onglet **Dépôts**, choisissez le dossier racine. Les dépôts sont rangés dans un sous-dossier par propriétaire, puis par nom.
3. Cochez les dépôts dans **À cloner** ou **À mettre à jour**, puis lancez l’action correspondante. Pour les forks, la mise à jour récupère aussi `upstream`. La colonne **Mettre à jour upstream** permet de sélectionner les forks à synchroniser : l’action fusionne la branche par défaut du parent dans la branche par défaut locale, puis pousse vers GitHub sans force-push. Le dépôt doit être propre et la branche locale par défaut active. Une mise à jour réussie est signalée par une coche verte ; une croix rouge dans la colonne upstream indique que le dépôt n’est pas un fork. Git doit être installé et accessible dans le `PATH`.

La langue de l’interface peut être choisie dans le premier onglet : français, anglais, espagnol ou allemand. Le choix est mémorisé.

Le troisième onglet **Log** affiche les opérations et leurs erreurs avec la date et l’heure au format de la langue sélectionnée. Un fichier `LogGitRepoUpdateManager-YYYY_MM_JJ-HH_MM_SS.log` est créé à côté de l’application pour chaque session.

Le jeton est chiffré avec DPAPI pour le compte Windows courant dans `tokent.txt`, à côté de l’application. La liste des dépôts est mise en cache dans `repositories.json` après chaque chargement réussi et restaurée au démarrage ; son actualisation depuis GitHub se fait uniquement avec le bouton **Charger les dépôts**. Le chemin ainsi que la taille, la position et l’état de la fenêtre sont enregistrés dans `repositories.xml` à la fermeture.

## English

WPF application for managing GitHub repositories accessible with a personal access token.

### Usage

1. In the **GitHub** tab, enter a personal access token. Click **Save and test token** to encrypt it and check access to GitHub; the button turns green when the test succeeds. Click **Load repositories** to load the repositories. The token must grant read access to the repositories you want to manage.
2. In the **Repositories** tab, choose the root folder. Repositories are placed in a subfolder for each owner, then in a folder named after the repository.
3. Select repositories using **Clone** or **Update**, then run the corresponding action. For forks, Update also fetches `upstream`. Use **Update from upstream** to synchronize selected forks: it merges the parent's default branch into the local default branch, then pushes to GitHub without force-pushing. The working tree must be clean and the local default branch active. A successful update is marked with a green check; a red cross in the upstream column indicates the repository is not a fork. Git must be installed and available in `PATH`.

Choose the interface language in the first tab: French, English, Spanish, or German. The selection is remembered.

The third **Log** tab displays operations and errors with date and time formatted for the selected language. A `LogGitRepoUpdateManager-YYYY_MM_DD-HH_MM_SS.log` file is created next to the application for each session.

The token is encrypted with DPAPI for the current Windows account and stored in `tokent.txt` next to the application. If a token is saved, it is tested at startup. The repository list is cached in `repositories.json` after each successful load and restored at startup; it is fetched from GitHub only when **Charger les dépôts** is clicked. The repository path and the window size, position, and state are saved in `repositories.xml` when the application closes.
