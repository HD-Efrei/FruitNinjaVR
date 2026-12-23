# Fruit Ninja VR

Unity **6000.4.2f1**, pipeline **URP**. Scene de demarrage : `Assets/Scenes/SampleScene.unity`.

## Lancer le projet

Sous Windows, installer Unity 6000.4.2f1 et double-cliquer sur **TesterProjet.cmd**. Pour Android et Quest, ajouter à Unity les modules **Android Build Support**, **OpenJDK** et **Android SDK & NDK Tools**.

- **Windows** : menu clavier/souris ou casque PCVR.
- **Android sur PC** : installation et lancement de l'APK de simulation dans un emulateur.
- **Quest** : installation et lancement de l'APK casque sur un Quest branche en USB.

Les builds absents sont generes automatiquement. Fermer le projet dans Unity pendant cette compilation. Les builds generes sont dans `Builds/Distribution` et sont exclus de Git.

Android Studio et Meta XR Simulator ne sont pas necessaires. Le premier lancement Android prepare les composants manquants dans le profil utilisateur : Internet, plusieurs Go de disque et acceptation des licences Google sont necessaires. La virtualisation et Windows Hypervisor Platform doivent etre disponibles.

Le lancement interactif de l'emulateur utilise jusqu'a quatre coeurs logiques du PC. Les profils de ressources du comparateur sont regles separement.

Pour le Quest, activer le mode developpeur et autoriser le debogage USB. Le mode PCVR necessite un PC compatible et le runtime OpenXR du casque. La simulation ne remplace pas une validation sur casque reel.

## Ouvrir dans Unity

Ajouter le dossier du projet dans Unity Hub, attendre l'import des packages et ouvrir `SampleScene`. Conserver `Assets` avec les fichiers `.meta`, `Packages` et `ProjectSettings`.

Dans **Tools > Simulation VR**, choisir **Clavier Unity** ou **Casque reel**, puis lancer **Play**.

Pour vérifier les ajouts de la Part 2, utiliser la zone **Test fruit** pour essayer le fruit normal (+1), le bonus (+5) et la bombe (−3). En mode Play, la hiérarchie permet d'observer les pools `Pool_…` et `EffectPools` pendant une partie et au retour au menu. Les journaux du build indiquent la variante chargée avec `FX_ADDRESSABLES_READY` et `SWORD_ADDRESSABLES_READY`.

## Commandes

- **Tab** : basculer entre deplacement et manipulation des peripheriques.
- **ZQSD / WASD**, **fleches**, **A/E ou Q/E** : deplacement, rotation et hauteur selon le clavier.
- **Y** et **X** : afficher les commandes du simulateur et des controleurs.
- **Echap / F1** : ouvrir les parametres dans les builds. Sur Quest, utiliser le bouton Menu de la manette gauche.

Couper le fruit Start pour demarrer, les fruits pour marquer et eviter les bombes.

## Effets et sabres Addressables

Le package Addressables **5.0.0** est configure avec les groupes `FX_PCVR` et `FX_Quest`, contenant les variantes du jus de fruit et de l'explosion. Le jeu charge leurs prefabs avant de preparer les pools : `FX/PCVR/FruitJuice` et `FX/PCVR/Explosion` sur Windows, `FX/Quest/FruitJuice` et `FX/Quest/Explosion` sur Android.

Dans l'editeur, le mode Addressables **Use Asset Database** permet de jouer sans generer les bundles. Les builds generent automatiquement le contenu local de leur plateforme. **Tools > Addressables** permet aussi de configurer les groupes et de generer ce contenu separement. Le build special de comparaison VFX contient les deux variantes.

Les ressources restent chargees entre les parties. Elles sont liberees a la sortie de la scene, apres la destruction des clones actifs et inactifs. Si le chargement echoue, un message propose de reessayer ; les coupes attendent que les effets soient disponibles.

Les groupes `Weapons_PCVR` et `Weapons_Quest` contiennent les variantes du sabre, aux adresses `Weapons/PCVR/Sabre` et `Weapons/Quest/Sabre`. Les deux controleurs instancient la variante chargee par `AddressableSword`. Les prefabs partagent la meme base de coupe et de collision. La version PCVR utilise 1 072 triangles et le materiau detaille d'origine ; la version Quest utilise 237 triangles, Simple Lit et une texture de base limitee a 512 pixels sur Android, sans les cartes normales et de masque du materiau PCVR.

`PlatformAddressablesBuild` regle explicitement `IncludeInBuild` pour les groupes de chaque plateforme ; leur nom n'effectue aucun filtrage. Les variantes non retenues sont exclues des bundles de distribution. A l'execution, seuls les prefabs demandes et leurs dependances sont charges : la geometrie de collision commune reste necessaire sur les deux plateformes. Les handles des sabres restent conserves tant que leurs clones existent, y compris lorsque les controleurs sont inactifs.

## Comparer et generer les builds

Fermer Unity, puis double-cliquer sur **Comparaison builds/LancerComparaison.cmd**. Le [comparateur](<Comparaison builds/README.md>) mesure Windows natif et trois profils de ressources Android emules. Ses resultats restent locaux et ne predisent pas les performances d'un Quest.

Pour refaire la comparaison **Part 1 / Part 2** du TP, activer **Development Build** pour chaque build Windows, puis connecter **Unity Profiler** au jeu lancé. La version Part 1 est disponible au commit `82c8c0c`. Mesurer trois parties de 30 secondes par version sur le même PC, avec les mêmes réglages et un scénario identique après le chargement initial.

Dans Unity, utiliser **Tools > Livrables** pour générer Windows ou Android, y compris après une mise à jour des sources si un ancien build local existe déjà. Avec Unity fermé :

```powershell
powershell -ExecutionPolicy Bypass -File .\GenererLivrables.ps1
```

Les archives sont dans `Builds`. Pour jouer sans reconstruire, fournir l'archive complete des livrables separement du depot. Les APK Quest ARM64 et simulation PC x86-64 sont distincts.

Pour une installation de Unity ailleurs, utiliser `-UnityPath` avec les scripts PowerShell. `LancerAndroid.ps1` accepte aussi `-SdkPath`, `-AvdName` et `-DeviceSerial`.
