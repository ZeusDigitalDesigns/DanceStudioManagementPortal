<div align="center">
  <img src="EatonvilleDanceStudio/wwwroot/images/logo/eds-logo.svg"
       alt="Eatonville Dance Studio Logo"
       width="320" />

  <h3>Full-Stack Dance Studio Management Portal & Public Community Hub</h3>

  <p>
    <img src="https://img.shields.io/badge/.NET-10.0-ff10f0?style=for-the-badge&logo=dotnet&logoColor=white"
         alt=".NET 10" />
    <img src="https://img.shields.io/badge/ASP.NET%20Core-MVC-131314?style=for-the-badge&logo=dotnet&logoColor=ff10f0"
         alt="ASP.NET Core MVC" />
    <img src="https://img.shields.io/badge/SQL%20Server-EF%20Core-ff10f0?style=for-the-badge&logo=microsoftsqlserver&logoColor=white"
         alt="SQL Server & EF Core" />
    <img src="https://img.shields.io/badge/Azure-App%20Service-131314?style=for-the-badge&logo=microsoftazure&logoColor=ff10f0"
         alt="Azure App Service" />
  </p>
</div>

---

## Overview

The **Eatonville Dance Studio Management Portal** is a full-stack web
application built for studio directors, instructors, parents, dancers, and
the local Eatonville community.

It pairs a **public, visitor-friendly storefront** (requiring no login) with
**role-based internal dashboards** for managing classes, rosters, tuition,
competitions, fundraisers, and private rehearsal videos.

---

## Screenshots

### Landing Page, Hero Carousel & Spotlight Cards

<div align="center">
  <img src="EatonvilleDanceStudio/wwwroot/docs/screenshots/landing-hero.png"
       alt="Eatonville Dance Studio Landing Page and Spotlight Cards"
       width="100%" />
</div>

### Studio Gallery, Community Calendar & Message the Director
<div align="center">
  <img src="EatonvilleDanceStudio/wwwroot/docs/screenshots/landing-contact.png"
       alt="Studio Gallery, Fundraisers, Contact Card and Message the Director"
       width="100%" />
</div>

---

## Key Features

### Public Visitor Experience (No Login Required)
* **Animated Landing Page:** Full-width hero carousel, interactive studio
  photo gallery, live weather widget, and competition banners.
* **Read-Only Class & Competition Schedules:** Visitors, prospective
  families, and grandparents can browse classes, call times, and events.
* **Public Evening Yoga Portal:** Dedicated drop-in schedule, pricing
  breakdown, and direct inquiry form.
* **Community Fundraiser Board:** Public calendar for bake sales, showcases,
  and road-to-Nationals fundraisers.
* **Quick Contact & "Message the Director":** Embedded contact card, global
  footer bar, and anonymous inquiry form routed straight to the Director's
  inbox.
* **Dark & Light Mode:** High-contrast neon-pink dark theme (`#ff10f0` on
  `#131314`) with a persistent Light Mode toggle.

### Role-Based Studio Portal (RBAC)
* **Director Dashboard:** Full user/role management, studio messaging inbox,
  class and fundraiser administration, and financial oversight.
* **Instructor Dashboard:** Class rosters, attendance, and rehearsal
  management with a distraction-free flat dark theme.
* **Parent & Dancer Dashboards:** Personalized schedules, tuition/ledger
  visibility, and studio updates.
* **Member-Only Video Vault:** Secure, authenticated access to choreography
  and rehearsal videos—hidden from unauthenticated visitors.

---

## Tech Stack

| Layer | Technology |
| :--- | :--- |
| **Backend** | C#, .NET 10, ASP.NET Core MVC, ASP.NET Core Identity |
| **Data** | Entity Framework Core, SQL Server |
| **Frontend** | Razor Views, Bootstrap 5, Custom CSS3 (`data-theme`) |
| **Testing** | xUnit (`EatonvilleDanceStudio.Tests`) |
| **CI/CD & Hosting** | GitHub Actions, Azure App Service |

---

## Getting Started Locally

### Prerequisites
* [.NET 10 SDK](https://dotnet.microsoft.com/download)
* SQL Server (LocalDB or Docker / OrbStack SQL Server container)

### Setup & Run
1. **Clone the repository:**
   ```bash
   git clone [https://github.com/ZeusDigitalDesigns/DanceStudioManagementPortal.git](https://github.com/ZeusDigitalDesigns/DanceStudioManagementPortal.git)
   cd DanceStudioManagementPortal
