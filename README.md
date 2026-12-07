![Eatonville Dance Studio Logo](EatonvilleDanceStudio/wwwroot/images/logo/eds-logo.svg)
## Full-Stack Dance Studio Management Portal & Public Community Hub

![.NET 10](https://img.shields.io/badge/.NET-10-512bd4) ![ASP.NET Core MVC](https://img.shields.io/badge/ASP.NET%20Core-MVC-512bd4) ![SQL Server & EF Core](https://img.shields.io/badge/Database-SQL%20Server%20%26%20EF%20Core-cc2927) ![Azure App Service](https://img.shields.io/badge/Hosted-Azure%20App%20Service-0078d4) ![C# 14](https://img.shields.io/badge/C%23-14-purple) ![Stripe Checkout](https://img.shields.io/badge/Payments-Stripe-635bff) ![Cloudflare Turnstile](https://img.shields.io/badge/Security-Turnstile-f38020)

A full-stack **.NET 10** and **ASP.NET Core MVC** web application built
with **C# 14**, **Entity Framework Core**, and **SQL Server** for
[ZeusDigitalDesigns](https://github.com/orgs/ZeusDigitalDesigns/repositories), designed to
eliminate the logistical overhead of running a modern dance studio while
giving families, staff, and visitors a fast, focused experience.

Built and engineered by **Zac Kimball**
([ZeusDigitalDesigns](https://github.com/orgs/ZeusDigitalDesigns/repositories)).

## Why This Project Matters

* **For Studio Owners & Clients:** Replaces scattered spreadsheets,
  manual fee tracking, and fragmented announcements with one organized
  platform covering class enrollment, tuition and fundraiser balances,
  costume orders, competition schedules, private lesson requests, and
  rehearsal media.
* **For Engineering Teams & Hiring Managers:** Demonstrates real-world
  domain modeling, role-based access control (RBAC), transactional
  enrollment guards, immutable ledger accounting, automated **xUnit**
  testing, **GitHub Actions** CI/CD, and cloud deployment on
  **Azure App Service**.

## Key Capabilities & Engineering Highlights

### Role-Based Portals & Operational Workflows
* **Director:** Approve pending parent accounts, manage instructors (add or
  safely deactivate staff, assign dance classes, and log or approve payroll
  hours), create classes and studio events, manage invoices and monthly
  billing, review time logs and export payroll CSVs, manage costume orders
  (including Paid/Unpaid payment toggles) and dancer rosters, distribute
  fundraiser credits, manage rehearsal videos, and send direct messages or
  studio-wide blasts.
* **Instructor:** View chronological daily and weekly teaching schedules with
  enrollment counts and live attendance status, monitor dancer medical and
  safety alerts (EpiPen, inhaler, and allergy flags), log payroll hours for
  Director approval, open and track private lesson slots, record attendance,
  post class announcements, upload or delete practice videos in the Video
  Vault, and view assigned studio events and studio blasts.
* **Parent (Family Hub):** Manage linked dancers, sign seasonal
  waivers, maintain medical and allergy alerts, track enrollments and
  balances, pay via Stripe Checkout, update costume statuses, and reply
  to studio messages.
* **Dancer:** View active weekly class schedules, competition updates, and
  rehearsal video vault resources.

### Public Visitor Experience (No Login Required)
* **Catalog & Schedules:** Browse recreational and competition class
  details, schedules, age ranges, skill levels, and event itineraries
  without creating an account.
* **Specialty Programs & Inquiries:** Explore private lesson blocks,
  studio room rentals, evening yoga details, active community
  fundraisers, and direct contact forms routed to the studio director.
* **Theme Support:** Features a high-contrast neon-pink dark UI
  (`#ff10f0` on `#131314`) alongside a persistent Light Mode toggle.

### Architecture, Security & Quality
* **Data Integrity & Transactions:** Uses Entity Framework Core with
  SQL Server, strict checks on class enrollment and capacity, and
  immutable fundraiser credit transactions.
* **Edge & Form Protection:** Protects public form submissions with
  Cloudflare Turnstile (failing closed when keys are unconfigured) and
  supports proxying and origin protection behind Cloudflare.
* **Testing & Delivery:** Backed by **xUnit** tests
  (`EatonvilleDanceStudio.Tests` / unit test suite) and **GitHub Actions**
  CI/CD targeting **Azure App Service**.

## Tech Stack

| Layer | Technology |
| :--- | :--- |
| **Backend** | C# 14, .NET 10, ASP.NET Core MVC, ASP.NET Core Identity |
| **Data** | Entity Framework Core, SQL Server |
| **Frontend** | Razor Views, Bootstrap 5, Custom CSS3 (`data-theme`) |
| **Payments & Security** | Stripe Checkout, Cloudflare Turnstile |
| **Testing & Hosting** | xUnit, GitHub Actions, Azure App Service |

## Getting Started Locally

1. **Prerequisites:** Install the **.NET 10 SDK** and **SQL Server**
   (LocalDB or a containerized SQL Server instance).
2. **Configure Secrets:** Set your SQL Server connection string, Stripe
   keys, and `Turnstile__SiteKey` / `Turnstile__SecretKey` via user
   secrets or environment variables.
3. **Apply Migrations & Run:**
   ```bash
   dotnet ef database update --project EatonvilleDanceStudio
   dotnet run --project EatonvilleDanceStudio
   ```
4. **Run Tests:**
   ```bash
   dotnet test
   ```

## Screenshots


* **Public Pages**
  * [Landing Page Hero](EatonvilleDanceStudio/wwwroot/docs/landing-hero.png)
  * [Landing Page Contact](EatonvilleDanceStudio/wwwroot/docs/landing-contact.png)
  * [Classes Catalog](EatonvilleDanceStudio/wwwroot/docs/public-classes.png)
  * [Competitions](EatonvilleDanceStudio/wwwroot/docs/public-comps.png)
  * [Private Lessons](EatonvilleDanceStudio/wwwroot/docs/public-privatelessons.png)
  * [Studio Rentals](EatonvilleDanceStudio/wwwroot/docs/public-studiorentals.png)
  * [Yoga](EatonvilleDanceStudio/wwwroot/docs/public-yoga.png)
  * [Login](EatonvilleDanceStudio/wwwroot/docs/public-login.png)
  * [Register](EatonvilleDanceStudio/wwwroot/docs/public-register.png)
* **Parent Portal**
  * [Parent Dashboard (Upper)](EatonvilleDanceStudio/wwwroot/docs/parent-landingupper.png)
  * [Parent Dashboard (Lower)](EatonvilleDanceStudio/wwwroot/docs/parent-landinglower.png)
  * [Parent Light View](EatonvilleDanceStudio/wwwroot/docs/parent-lightview.png)
  * [Parent Video Vault](EatonvilleDanceStudio/wwwroot/docs/parent-videovault.png)
* **Director Portal**
  * [Director Navbar](EatonvilleDanceStudio/wwwroot/docs/director-navbar.png)
  * [Director Dashboard (Upper)](EatonvilleDanceStudio/wwwroot/docs/director-dashboardupper.png)
  * [Director Dashboard (Lower)](EatonvilleDanceStudio/wwwroot/docs/director-dashboardlower.png)
  * [Director Fundraisers](EatonvilleDanceStudio/wwwroot/docs/director-fundraisers.png)

## Author & Contact

Developed by **Zac Kimball** — [ZeusDigitalDesigns](https://github.com/orgs/ZeusDigitalDesigns/repositories).
