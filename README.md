# Fruit Ninja VR

Unity **6000.4.2f1**, pipeline **URP**. Scene de demarrage : `Assets/Scenes/SampleScene.unity`.

## Lancer le projet

Installer Unity avec **Android Build Support**, **OpenJDK** et **Android SDK & NDK Tools**, puis double-cliquer sur **TesterProjet.cmd** :

- **Windows** : menu clavier/souris ou casque PCVR.
- **Android sur PC** : installation et lancement de l'APK de simulation dans un emulateur.
- **Quest** : installation et lancement de l'APK casque sur un Quest branche en USB.

Les builds absents sont generes automatiquement. Fermer le projet dans Unity pendant cette compilation. Les builds generes sont dans `Builds/Distribution` et sont exclus de Git.

Android Studio et Meta XR Simulator ne sont pas necessaires. Le premier lancement Android prepare les composants manquants dans le profil utilisateur : Internet, plusieurs Go de disque et acceptation des licences Google sont necessaires. La virtualisation et Windows Hypervisor Platform doivent etre disponibles.

Pour le Quest, activer le mode developpeur et autoriser le debogage USB. Le mode PCVR necessite un PC compatible et le runtime OpenXR du casque. La simulation ne remplace pas une validation sur casque reel.

## Ouvrir dans Unity

Ajouter le dossier du projet dans Unity Hub, attendre l'import des packages et ouvrir `SampleScene`. Conserver `Assets` avec les fichiers `.meta`, `Packages` et `ProjectSettings`.

Dans **Tools > Simulation VR**, choisir **Clavier Unity** ou **Casque reel**, puis lancer **Play**.

## Commandes

- **Tab** : basculer entre deplacement et manipulation des peripheriques.
- **ZQSD / WASD**, **fleches**, **A/E ou Q/E** : deplacement, rotation et hauteur selon le clavier.
- **Y** et **X** : afficher les commandes du simulateur et des controleurs.
- **Echap / F1** : ouvrir les parametres dans les builds. Sur Quest, utiliser le bouton Menu de la manette gauche.

Couper le fruit Start pour demarrer, les fruits pour marquer et eviter les bombes.

## Comparer et generer les builds

Fermer Unity, puis double-cliquer sur **Comparaison builds/LancerComparaison.cmd**. Le [comparateur](<Comparaison builds/README.md>) mesure Windows natif et trois profils de ressources Android emules. Ses resultats restent locaux et ne predisent pas les performances d'un Quest.

Dans Unity, utiliser **Tools > Livrables** pour generer Windows ou Android. Avec Unity ferme :

```powershell
powershell -ExecutionPolicy Bypass -File .\GenererLivrables.ps1
```

Les archives sont dans `Builds`. Pour jouer sans reconstruire, fournir l'archive complete des livrables separement du depot. Les APK Quest ARM64 et simulation PC x86-64 sont distincts.

Pour une installation de Unity ailleurs, utiliser `-UnityPath` avec les scripts PowerShell. `LancerAndroid.ps1` accepte aussi `-SdkPath`, `-AvdName` et `-DeviceSerial`.
