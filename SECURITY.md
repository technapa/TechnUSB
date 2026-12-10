# Security policy · Politique de sécurité

## English

### Supported versions

Only the [latest release](https://github.com/technapa/TechnUSB/releases/latest) receives security fixes. Please update before reporting a problem.

| Version | Supported |
|---|---|
| Latest release | Yes |
| Older releases | No |

### Reporting a vulnerability

Please **do not open a public issue** for a security problem.

Report it privately through GitHub: open the repository's **Security** tab, then **Report a vulnerability** ([direct link](https://github.com/technapa/TechnUSB/security/advisories/new)). Only the maintainer can read the report.

Please include:

- the TechnUSB version (shown at the bottom of the window or in the properties of `TechnUSB.exe`) and your Windows version;
- what an attacker could do, and under which conditions (local account, administrator rights, physical access to a USB drive…);
- the steps to reproduce it, using a USB drive that holds **no data you need**.

### What to expect

- An acknowledgement within 7 days.
- A first assessment within 30 days, saying whether the problem is confirmed and how it will be fixed.
- Once a fix is released, a published security advisory that credits you, unless you prefer to stay anonymous.

TechnUSB is maintained by one person in their spare time, so these delays are targets, not guarantees.

### Scope

In scope: the TechnUSB application, its embedded PowerShell scripts, the build script and the GitHub Actions workflow in this repository.

Out of scope: vulnerabilities in Windows, .NET or PowerShell themselves (report them to Microsoft), and attacks that already require administrator rights on the computer.

TechnUSB formats drives and runs CHKDSK with administrator rights after a Windows confirmation (UAC). Any way to format or modify a drive other than the one the user selected and confirmed is treated as a high-severity problem.

## Français

### Versions prises en charge

Seule la [dernière release](https://github.com/technapa/TechnUSB/releases/latest) reçoit des correctifs de sécurité. Merci de mettre à jour avant de signaler un problème.

| Version | Prise en charge |
|---|---|
| Dernière release | Oui |
| Versions plus anciennes | Non |

### Signaler une faille

Merci de **ne pas ouvrir de ticket public** pour un problème de sécurité.

Signalez-le en privé par GitHub : ouvrez l'onglet **Security** du dépôt, puis **Report a vulnerability** ([lien direct](https://github.com/technapa/TechnUSB/security/advisories/new)). Seul le mainteneur peut lire le signalement.

Merci d'indiquer :

- la version de TechnUSB (affichée en bas de la fenêtre ou dans les propriétés de `TechnUSB.exe`) et votre version de Windows ;
- ce qu'un attaquant pourrait faire, et dans quelles conditions (compte local, droits administrateur, accès physique à une clé USB…) ;
- les étapes pour reproduire le problème, avec une clé USB qui ne contient **aucune donnée utile**.

### Délais

- Un accusé de réception sous 7 jours.
- Une première analyse sous 30 jours, qui dit si le problème est confirmé et comment il sera corrigé.
- Une fois le correctif publié, un avis de sécurité public qui vous cite, sauf si vous préférez rester anonyme.

TechnUSB est maintenu par une seule personne sur son temps libre : ces délais sont des objectifs, pas des garanties.

### Périmètre

Inclus : l'application TechnUSB, ses scripts PowerShell intégrés, le script de compilation et la compilation automatique GitHub Actions de ce dépôt.

Exclus : les failles de Windows, .NET ou PowerShell eux-mêmes (à signaler à Microsoft), et les attaques qui exigent déjà les droits administrateur sur l'ordinateur.

TechnUSB formate des disques et lance CHKDSK avec les droits administrateur, après une confirmation Windows (UAC). Tout moyen de formater ou de modifier un autre disque que celui choisi et confirmé par l'utilisateur est traité comme un problème grave.
