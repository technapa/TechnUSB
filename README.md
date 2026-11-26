# TechnUSB pour Windows

Portage natif C# / WPF de l’application SwiftUI présente dans `C:\ChatGPT\Dev app\TechnUSB`. Interface française, Windows 10/11 x64. Le projet macOS reste intact.

## Démarrer

Dans `dist\TechnUSB`, double-cliquer sur **TechnUSB.exe**. La version portable inclut .NET : aucune installation du runtime n’est nécessaire. Conserver le dossier `Scripts` à côté de l’exécutable. L’archive `dist\TechnUSB-Windows-x64.zip` contient l’ensemble à copier sur un autre PC.

Brancher un disque USB puis le sélectionner à gauche. La liste s’actualise toutes les dix secondes ; le bouton Actualiser permet une détection immédiate. Les disques internes sont masqués par défaut. Les supports masqués individuellement sont mémorisés dans `%LOCALAPPDATA%\TechnUSB\preferences.json`.

Interface à la charte TN v2 « TN Bibliothèque » (`C:\Dev\TN-STYLE.md`) : barre supérieure avec contrôle segmenté « Supports externes | Tous les disques », bandeau d'état, barre latérale (types de disques, recherche, volumes), cartes sur canevas gris. Thème clair ou sombre et couleurs de contraste (accent, texte sur l'accent, bandeau) réglables dans les Paramètres. La taille et la position des fenêtres sont restaurées à la réouverture. Ces réglages sont dans `%LOCALAPPDATA%\TechnUSB\settings.json`. L'icône est générée par `Assets\make_icon.py` (Python + Pillow).

## Fonctions

- Informations du volume et du matériel, capacités, secteur logique, série, bus, VID/PID et vitesse USB lorsque le pilote du hub les expose. Copie des informations et ouverture dans l’Explorateur.
- Filtres : clés USB, disques / SSD USB, autres supports, disques internes et supports masqués.
- Débit séquentiel sur 256 Mio, 1 Gio ou 4 Gio ; accès Win32 sans cache Windows, écritures synchrones. Résultats en Mo/s décimaux. Un fichier unique et exclusif est supprimé par Windows à la fermeture de son handle, y compris après annulation.
- Diagnostic : CHKDSK en lecture seule, 400 écritures puis 400 lectures aléatoires de 4 Kio dans un fichier temporaire de 64 Mio, puis débit sur 256 Mio. Rapport copiable. Une vérification CHKDSK refusée ne devient jamais un résultat « sain ».
- Formatage complet d’un disque externe en GPT avec un seul volume FAT32, exFAT ou NTFS. Confirmation par saisie de `EFFACER N`, puis élévation UAC. Nouvelle vérification de l’identité, taille, série, bus et des protections dans le processus administrateur avant effacement. Disques de démarrage, système, internes, inconnus, hors ligne, en lecture seule ou avec fichier d’échange refusés.

## Adaptations et limites

APFS reste propre à la version Mac ; NTFS le remplace dans cette version. FAT32 est limité ici aux disques de 32 Gio maximum et ne permet pas le test de 4 Gio. Le formatage efface **toutes les partitions du disque physique**, pas seulement le volume sélectionné. Il n’est pas annulable après son lancement.

Seuls les volumes locaux dotés d’une lettre et associés à un disque physique sont présentés. Un disque sans partition ou sans lettre doit d’abord être préparé dans Gestion des disques. Les bus USB, SD, MMC et IEEE 1394 sont reconnus comme externes ; les boîtiers Thunderbolt exposés comme NVMe sont volontairement exclus du formatage faute d’identification externe fiable.

Les informations USB ne sont pas déduites du nom commercial. Certains pilotes refusent les requêtes de hub : l’application indique alors « Non disponible ». SuperSpeedPlus est affiché « 10 Gbit/s ou plus », sans inventer une distinction 10/20 Gbit/s. Le débit faible peut provenir du support lui-même et ne prouve pas un défaut de câble. Les tests mesurent les performances, pas la capacité réelle complète ni la santé SMART.

CHKDSK peut demander des droits administrateur. Si son rapport le signale, relancer TechnUSB avec « Exécuter en tant qu’administrateur ». L’application n’ajoute aucune option de réparation CHKDSK et ne programme aucune réparation au redémarrage.

## Compiler et vérifier

SDK .NET 10 avec les composants Windows Desktop :

```powershell
.\build.ps1
.\build.ps1 -Portable
& 'C:\Program Files\dotnet\dotnet.exe' run --project Tests\TechnUSB.Tests.csproj -c Release
.\Tests\FormatGuard.Tests.ps1
.\bin\Release\net10.0-windows\TechnUSB.exe --smoke-test
```

Les tests vérifient les protections de formatage, le décodage USB, la détection Windows et les E/S temporaires (débit, latence, annulation, nettoyage). `--smoke-test` démarre la vraie interface, sélectionne un volume interne sans lancer d’opération et produit deux captures et un JSON dans le dossier de l’exécutable.

Validation réalisée sur cette machine : compilation, détection du disque interne et interface, E/S sans cache, annulation et nettoyage. **Aucun disque n’a été formaté.** La détection de vitesse USB et le formatage restent à valider sur un support USB de test, aucun n’étant connecté pendant le développement. L’exécutable n’est pas signé numériquement.

Références techniques Microsoft : [requêtes de vitesse USB](https://learn.microsoft.com/en-us/windows-hardware/drivers/ddi/usbioctl/ni-usbioctl-ioctl_usb_get_node_connection_information_ex), [indicateurs SuperSpeed](https://learn.microsoft.com/en-us/windows-hardware/drivers/ddi/usbioctl/ns-usbioctl-_usb_node_connection_information_ex_v2). Les structures sont conformes aux en-têtes du SDK Windows installé.
