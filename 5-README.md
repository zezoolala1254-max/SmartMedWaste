# Smart Med-Waste

A web application for tracking medical waste shipments from the healthcare facility that produces them, through a transport carrier, to the treatment station that processes them. Every status change is recorded in a tracking log, so each shipment has a full history.

It started as a university research project (analysis and design). This repository is my own implementation of it.

## Live demo

https://smartmedwaste.runasp.net

Hosted on a free tier (MonsterASP.NET free plan, SQL Server database), so the first load after a quiet period can be slow. It is a demo with test data only, so please do not enter real or personal information. Accounts are created through the registration page and need Admin approval before they can sign in, so I do not publish a shared login. Contact me if you would like a demo account.

## Features

- **Role-based accounts:** Admin, Facility, Carrier and Station, built on ASP.NET Core Identity with cookie authentication.
- **Registration with admin approval:** new users pick a role and cannot sign in until an Admin approves them.
- **Management pages** for Facilities, Carriers and Stations (create, edit, delete, list), restricted by role.
- **Shipment workflow:**
  - A Facility registers a shipment (waste type, weight, notes).
  - A Carrier moves it `Registered -> PickedUp -> InTransit -> Arrived`.
  - A Station marks it `Processed`, which creates a processing record.
  - A shipment can be cancelled (with a required reason) by the roles allowed to do so, until it is processed.
  - An Admin can override transitions in an emergency. Overrides are marked in the log.
- **Tracking timeline:** every status change is saved as a `TrackingLog` entry (status, who changed it, notes, time).
- **Data isolation:** Facility, Carrier and Station users only see the shipments that belong to their own organization.
- **Concurrency check and paging:** a stale page cannot overwrite a newer status change, and the shipment lists are paged per section.
- **QR sign-in:** the login page shows a QR code. A phone that is already signed in scans it, taps Approve, and the computer is signed in. Codes are single-use and expire after 2 minutes.
- **QR code** on each shipment's details page that links to that shipment (generated with QRCoder).

Transition rules live in `ShipmentStatusPolicy`.

## Tech stack

- C# / .NET 10
- ASP.NET Core MVC (Razor views)
- Entity Framework Core 10 with SQL Server (LocalDB for development), code-first migrations
- ASP.NET Core Identity with roles
- QRCoder

## Project structure

```
Smart_MedWaste/
  Smart_MedWaste.slnx
  Smart_MedWaste/
    Controllers/   Account, Admin, Facility, Carrier, Station, Shipment, Home
    Models/        Shipment, TrackingLog, ProcessingRecord, ShipmentStatus, ShipmentStatusPolicy, ...
    Data/          ApplicationDbContext, DbInitializer (seeds roles and the admin user)
    Migrations/    EF Core migrations
    Views/         Razor views
```

## Getting started

Requirements: .NET 10 SDK and SQL Server LocalDB (included with Visual Studio).

1. Clone the repository and open `Smart_MedWaste/Smart_MedWaste.slnx` in Visual Studio, or use the CLI.
2. Check the connection string in `Smart_MedWaste/Smart_MedWaste/appsettings.json`. It points to a LocalDB instance named `ProjectModels`. Change it if your instance has another name.
3. Set the admin password with user secrets (it is not stored in the repository). From `Smart_MedWaste/Smart_MedWaste`:

   ```
   dotnet user-secrets set "AdminSettings:Password" "<choose a password>"
   ```

4. Create the database and run the app:

   ```
   dotnet ef database update
   dotnet run
   ```

On startup the app creates the four roles and an admin account (`admin@smartmedwaste.local`) using the password from your secrets. Sign in as the admin to approve new users.

## Status and limitations

This is a learning project and not production-ready.

- 204 xUnit tests in `Smart_MedWaste.Tests` cover the status and cancel policy, the shipment service queries and the HTTP endpoints. Run them from the repository root with `dotnet test Smart_MedWaste/Smart_MedWaste.Tests/Smart_MedWaste.Tests.csproj`.
- No driver mobile app or GPS tracking. The QR code only links to the shipment page.
- A pending QR sign-in code is kept in memory, so it is lost if the app restarts.
- The free host can be slow after a period of inactivity.
- No reports or dashboard yet.

## Author

Ziad Salah. [GitHub](https://github.com/zezoolala1254-max)

