# Partie Mohssine : explications simples

Ce fichier explique, étape par étape, ce qui a été ajouté et pourquoi.
Règle suivie partout : **la logique est dans `Hotel.Data` (services), les écrans (Web et Desktop) appellent seulement ces services.**

---

## Avant de lancer

1. **Packages NuGet** (déjà ajoutés dans `Hotel.Data/Hotel.Data.csproj`, Visual Studio les télécharge tout seul) :
   - `MailKit` : envoyer des e-mails
   - `QRCoder` : créer le QR Code
   - `QuestPDF` : créer le PDF
   - `ClosedXML` : lire / écrire des fichiers Excel
   - `CsvHelper` : lire / écrire des fichiers CSV
   - `Microsoft.EntityFrameworkCore.Relational` : le correctif dont parle le rapport (§4.9)
2. **Mot de passe MySQL** : mettre le vôtre dans `Hotel.Web/appsettings.json` (et `Hotel.Desktop/appsettings.json`).
3. **E-mails** : dans `appsettings.json`, section `Email`, mettre votre adresse Gmail + un « mot de passe d'application » Gmail, puis `"Enabled": true`.
   Tant que `Enabled` vaut `false`, l'e-mail n'est pas envoyé : il est seulement écrit dans les logs (pratique pour tester).
4. Pour lancer le site : clic droit sur `Hotel.Web` → *Définir comme projet de démarrage* → F5.

---

## Étape 1 : brancher le site web (`Hotel.Web/Program.cs`)

Le site web était le modèle vide de Visual Studio. On a ajouté :
- `LogConfig.Init()` : les mêmes fichiers logs que le Desktop.
- `AddDbContext<HotelDbContext>` : le site utilise **la même base** et le même `HotelDbContext` que le back-office.
- `AddScoped<AuthService>()`, etc. : on « enregistre » les services pour que les contrôleurs les reçoivent dans leur constructeur (c'est l'**injection de dépendances**).
- `AddAuthentication().AddCookie()` : quand le client se connecte, un **cookie** garde sa session.
- `UseAuthentication()` puis `UseAuthorization()` : l'ordre est important.

## Étape 2 : le compte client (`AccountController` + `Views/Account`)

- **Register** : on réutilise `AuthService.RegisterAsync` (de Sihame), qui **hache le mot de passe avec BCrypt** et crée la fiche `Client`.
- **Login** : `AuthService.LoginAsync` vérifie le mot de passe. Seuls les comptes **Client** peuvent se connecter au site.
  On met dans le cookie des « claims » (infos) : nom, e-mail, rôle et surtout **`ClientId`** (on en a besoin pour réserver).
- **Logout** : supprime le cookie.
- **Profile** : le client modifie son téléphone, son adresse, etc. (via `ClientService`).
- La validation des formulaires se fait avec des attributs (`[Required]`, `[EmailAddress]`...) dans `Models/AccountViewModels.cs` : elle marche côté navigateur **et** côté serveur.

## Étape 3 : les chambres (`RoomsController` + `Views/Rooms/Index.cshtml`)

- Affiche les **types de chambres avec leur photo** (les photos ajoutées par Oumayma dans le back-office sont dans `wwwroot/images/rooms`, donc visibles directement sur le site).
- Un formulaire **Arrivée / Départ / Personnes** cherche les chambres libres avec `RoomService.GetFreeRoomsAsync` (méthode d'Oumayma), puis on garde celles qui ont une capacité suffisante.
- Pas besoin d'être connecté pour voir les chambres.

## Étape 4 : réserver et « Mes réservations » (`ReservationsController`)

- `[Authorize(Roles = "Client")]` : il faut être connecté. Sinon le site renvoie vers la page de connexion.
- **Create (GET)** : page récapitulative avec le total.
- **Create (POST)** : appelle `ReservationService.CreateAsync` (Oumayma). Ce service vérifie la capacité et la disponibilité.
  Petit changement dans ce service : un paramètre `status` optionnel. Le back-office crée toujours en *Confirmée*, le site crée en **En attente** (comme dans le rapport).
- **Index** : la liste « Mes réservations » (nouvelle méthode `GetByClientAsync`).
- **Details** : le détail + le **QR Code** + bouton PDF + bouton Annuler.
- **Cancel** : passe la réservation à *Annulée* (`ChangeStatusAsync`) et envoie un e-mail.
- **Sécurité** : à chaque fois on vérifie `r.ClientId == CurrentClientId()`, un client ne peut pas voir la réservation d'un autre.

## Étape 5 : e-mail asynchrone (`IEmailService`, `EmailService`, `EmailTemplates`)

- `Hotel.Core/Interfaces/IEmailService.cs` : l'**interface** (comme prévu dans la conception du rapport).
- `Hotel.Data/Services/EmailService.cs` : l'implémentation avec **MailKit**. Toutes les méthodes sont `async` / `await` (`ConnectAsync`, `SendAsync`...), donc **l'interface ne se bloque pas** pendant l'envoi.
- En cas d'erreur (mauvais mot de passe Gmail...), l'erreur va dans les logs et **la réservation n'est pas annulée**.
- `EmailTemplates.cs` : le texte HTML des e-mails (confirmation, annulation).
- L'e-mail de confirmation contient le **bon PDF en pièce jointe**.

## Étape 6 : QR Code + PDF (`VoucherService`)

- `CreateQrCode(texte)` : **QRCoder** crée une image PNG. Le QR contient la **référence** de la réservation.
- `CreatePdf(reservation)` : **QuestPDF** crée le bon : client, chambre, dates, nuits, total, déjà payé, reste à payer et le QR Code.
- Utilisé **dans le Web** (bouton « Télécharger le bon (PDF) ») **et dans le Desktop** (onglet Réservations : boutons « Bon PDF » et « Envoyer le bon par e-mail »).
- `QuestPDF.Settings.License = LicenseType.Community;` : licence gratuite, obligatoire sinon QuestPDF affiche une erreur.

## Étape 7 : alertes (`AlertService` + onglet « Alertes »)

4 listes : **arrivées du jour**, **départs du jour**, **réservations en attente**, **paiements non soldés**.
- Au **démarrage** du Desktop, un message résume le nombre d'alertes (`MainWindow.xaml.cs`).
- L'onglet se **met à jour tout seul toutes les 5 minutes** (`DispatcherTimer`).

## Étape 8 : tableau de bord (`DashboardService` + onglet « Tableau de bord »)

- Cartes : **taux d'occupation** du jour, **réservations du mois**, **chiffre d'affaires** du mois et total.
- Graphiques en barres (simples `ProgressBar`, pas de bibliothèque) : CA des 6 derniers mois, réservations par statut, réservations par type de chambre.
- Le service calcule un `Percent` (la plus grande valeur = 100 %) qui donne la longueur de chaque barre.

## Étape 9 : import / export (`ImportExportService` + onglet « Import / Export »)

- **Export** des clients, réservations ou paiements en **Excel** (ClosedXML) ou **CSV** (CsvHelper, séparateur `;` pour Excel en français).
- **Import des clients** depuis un `.xlsx` ou `.csv` :
  chaque ligne est **vérifiée** (prénom et nom obligatoires, téléphone valide, pièce d'identité pas déjà utilisée).
  Les bonnes lignes sont ajoutées, les mauvaises sont listées dans un **rapport d'erreurs** (ex : « Ligne 3 : le prénom est obligatoire »).
- Astuce : exporter d'abord les clients pour avoir un fichier modèle avec les bonnes colonnes.

---

## Liste des fichiers

**Nouveaux**
- `Hotel.Core/Interfaces/IEmailService.cs`
- `Hotel.Data/Services/` : `EmailService.cs`, `EmailTemplates.cs`, `VoucherService.cs`, `AlertService.cs`, `DashboardService.cs`, `ImportExportService.cs`
- `Hotel.Web/Controllers/` : `AccountController.cs`, `RoomsController.cs`, `ReservationsController.cs`
- `Hotel.Web/Models/` : `AccountViewModels.cs`, `BookingViewModels.cs`
- `Hotel.Web/Views/` : `Account/*`, `Rooms/Index`, `Reservations/*`
- `Hotel.Desktop/Views/` : `AlertsView`, `DashboardView`, `ImportExportView`

**Modifiés**
- `Hotel.Data/Hotel.Data.csproj` (packages)
- `Hotel.Data/Services/ReservationService.cs` (paramètre `status` + `GetByClientAsync` + `GetDetailsAsync`)
- `Hotel.Desktop/Common/DbFactory.cs` (lecture des paramètres e-mail)
- `Hotel.Desktop/MainWindow.xaml(.cs)` (3 onglets + alertes au démarrage)
- `Hotel.Desktop/Views/ReservationsView.xaml(.cs)` (boutons Bon PDF / e-mail)
- `Hotel.Web/Program.cs`, `appsettings.json`, `_Layout.cshtml`, `_ViewImports.cshtml`, `Home/Index.cshtml`

---

## Ajout : connexion, utilisateurs et clients (back-office WPF)

Le cahier des charges demande que le back-office soit **réservé au personnel**, avec la gestion des **utilisateurs** et des **clients**.

### 1. Fenêtre de connexion (`LoginWindow.xaml(.cs)`)
- `App.xaml` démarre maintenant sur `LoginWindow.xaml` (au lieu de `MainWindow.xaml`).
- On vérifie l'e-mail et le mot de passe avec `AuthService.LoginAsync` (BCrypt, déjà fait par Sihame).
- Seuls les rôles **Admin** et **Employé** peuvent entrer. Un compte **Client** (site web) est refusé.
- L'utilisateur connecté est gardé dans `Common/Session.cs` (`Session.CurrentUser`).
- **Premier démarrage** : si la base n'a aucun admin, on en crée un automatiquement :
  - E-mail : `admin@hotel.ma`
  - Mot de passe : `Admin123!`
  (pensez à changer ce mot de passe dans l'onglet Utilisateurs).

### 2. Fenêtre principale (`MainWindow.xaml(.cs)`)
- Une barre en haut affiche « Connecté : … » et un bouton **Se déconnecter** (retour à la connexion).
- L'onglet **Utilisateurs** est **caché pour un employé** : seul l'admin gère le personnel.

### 3. Onglet Utilisateurs (`Views/UsersView` + `Hotel.Data/Services/UserService.cs`)
- Liste des employés et admins (les comptes clients du site ne sont pas affichés ici).
- **Recherche** par e-mail, **filtre** par rôle, **tri** en cliquant sur les colonnes, **pagination** (même `Pager` qu'Oumayma).
- **Ajouter / Modifier / Supprimer** avec la même petite fenêtre `FormDialog`.
- Le mot de passe est **haché avec BCrypt** avant d'être enregistré. En modification, champ vide = mot de passe inchangé.
- Sécurités simples : e-mail unique, on ne peut pas supprimer son propre compte, ni le dernier administrateur.

### 4. Onglet Clients (`Views/ClientsView` + `ClientService.cs`)
- **Recherche** par nom, prénom ou téléphone, **filtre** par ville, **tri** par colonne, **pagination**.
- **Ajouter / Modifier / Supprimer**. Nom et prénom obligatoires.
- Un client qui a des réservations **ne peut pas être supprimé** (message clair au lieu d'une erreur MySQL).
- Petits ajouts dans `ClientService` : paramètre `city` (filtre), tris supplémentaires, `GetCitiesAsync`, vérification avant suppression.

**Fichiers nouveaux** : `Hotel.Desktop/LoginWindow.xaml(.cs)`, `Hotel.Desktop/Common/Session.cs`, `Hotel.Desktop/Views/UsersView.xaml(.cs)`, `Hotel.Desktop/Views/ClientsView.xaml(.cs)`, `Hotel.Data/Services/UserService.cs`

**Fichiers modifiés** : `Hotel.Desktop/App.xaml`, `Hotel.Desktop/MainWindow.xaml(.cs)`, `Hotel.Data/Services/ClientService.cs`
