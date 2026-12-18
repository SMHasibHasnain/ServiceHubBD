<div align="center">

# ServiceHub BD

**A Business-Centric Local Service Discovery and Appointment Platform for Bangladesh**

DISCOVER · BOOK · CONNECT · GROW

[![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![PostgreSQL](https://img.shields.io/badge/PostgreSQL-15+-4169E1?logo=postgresql&logoColor=white)](https://www.postgresql.org/)
[![React 19](https://img.shields.io/badge/React-19-61DAFB?logo=react&logoColor=black)](https://react.dev/)
[![Vite](https://img.shields.io/badge/Vite-8-646CFF?logo=vite&logoColor=white)](https://vite.dev/)
[![Tailwind CSS v4](https://img.shields.io/badge/Tailwind_CSS-4-06B6D4?logo=tailwindcss&logoColor=white)](https://tailwindcss.com/)
[![Tests](https://img.shields.io/badge/integration_tests-57_passing-2ea44f)](server/tests)

**[Live demo](LIVE_DEMO_URL)** · [API health](https://servicehubbd.onrender.com/health) · [Demo logins](#-demo-accounts) · [Screenshots](#-screenshots) · [Run locally](#-run-locally)

<img src="assets/screenshots/01-home.png" alt="ServiceHub BD home page" width="900">

</div>

---

## Contents

- [What it is](#-what-it-is)
- [Demo accounts](#-demo-accounts)
- [Features by role](#-features-by-role)
- [Screenshots](#-screenshots)
- [Tech stack and architecture](#-tech-stack-and-architecture)
- [Roles and permissions](#-roles-and-permissions)
- [Run locally](#-run-locally)
- [Deployment](#-deployment)
- [Project structure](#-project-structure)
- [Testing](#-testing)
- [Status and roadmap](#-status-and-roadmap)

---

## 🔎 What it is

ServiceHub BD is a local service marketplace for Bangladesh: electricians, AC repair, cleaning, salons, IT support, tutors, photographers and more. It does two jobs at once:

1. **Customers** find *verified* local businesses, compare them by rating, reviews, price and area, and book an appointment slot.
2. **Businesses** get a lightweight operating system: appointments, a service catalogue with custom booking forms, customer CRM, reviews and replies, team roles, analytics and a subscription plan.

Around both sits a **trust layer** of platform staff: moderators verify businesses and handle reports, zone-based inspectors visit businesses in the field, and admins run users, roles, categories and billing.

**What makes it different**

- **Business-centric.** Every provider is a *business* with its own page, team, services and bookings. It is not a list of freelancers, and the platform doesn't dispatch jobs itself.
- **One login, many hats.** One account can be a customer, own a business, work as staff at another and be an inspector for Gazipur. You switch between *workspaces*, like Facebook Pages.
- **Trust is the product.** A business appears publicly only after moderator approval. Reviews come only from completed bookings. Money never buys ranking or the verified badge.
- **Built for Bangladesh.** The whole interface is in Bangla. Numbers show in Bangla digits, times in `Asia/Dhaka`, the week starts on Saturday, prices are in taka (৳), and zones follow division › district › upazila/thana › union/ward.

---

## 🔑 Demo accounts

> [!NOTE]
> The live demo runs on free hosting. **The first page load can take up to a minute** while the server wakes up. After that it's fast.

Every demo account uses the same password: **`Demo@1234`**

On the login page, type the **mobile number** (or the email) and the password. After logging in, open the **workspace switcher** in the top-right corner to move between the customer view and the role's workspace.

### Customers

| Role | Mobile number | Email | What to try |
|---|---|---|---|
| Customer | `01900000001` | `customer@demo.servicehub.bd` | Search, open a business page, book a service, see *My bookings* (one technician is on the way today), saved businesses, notifications |
| Customer 2 | `01900000002` | `customer2@demo.servicehub.bd` | Another customer with past bookings and reviews |

### A business team: *কুলব্রিজ এসি সার্ভিস* (CoolBridge AC Service)

One business with one account for every business role:

| Role | Mobile number | Email | What to try |
|---|---|---|---|
| Business owner | `01900000010` | `owner@demo.servicehub.bd` | Dashboard, confirm pending bookings, services, customer CRM, reply to reviews, team and leave requests, page design, analytics, subscription |
| Business manager | `01900000011` | `manager@demo.servicehub.bd` | Everything operational, without billing or deleting the business |
| Staff (technician) | `01900000012` | `staff@demo.servicehub.bd` | *My day*: today's assigned job, mark it on the way or started, complete it |
| Page moderator | `01900000013` | `pagemod@demo.servicehub.bd` | Reply to and report reviews, view bookings |
| Business analyst | `01900000014` | `banalyst@demo.servicehub.bd` | Read-only analytics, bookings and customers |
| Owner of a business waiting for verification | `01900000015` | `tutor@demo.servicehub.bd` | See what a business looks like before it is approved |

### Platform staff

| Role | Mobile number | Email | What to try |
|---|---|---|---|
| Admin | `01900000020` | `admin@demo.servicehub.bd` | Platform analytics, users, roles, all businesses, subscriptions and payments, categories, audit log |
| System moderator | `01900000021` | `moderator@demo.servicehub.bd` | Verification queue (one business is waiting), reports (one is open), moderation history |
| Inspector (Gazipur zone) | `01900000022` | `inspector@demo.servicehub.bd` | A scheduled field visit in Tongi, the checklist, findings and photos |
| Support agent | `01900000024` | `support@demo.servicehub.bd` | Look up users, platform analytics |
| Platform analyst | `01900000025` | `analyst@demo.servicehub.bd` | Read-only view of every business and platform analytics |

> [!IMPORTANT]
> This is a shared demo: anyone can log in with these accounts, so **please don't change their passwords or delete data**. Every person, business, phone number and review in the demo is **fictional**. No SMS is ever sent to the demo numbers.

There is no public **super admin** demo account on purpose: a super admin can edit the homepage and make other people admins.

---

## ✨ Features by role

<details open>
<summary><b>Customer</b></summary>

- Search by service, area (division → ward) and category, with Banglish input.
- Business pages: verified badge, rating breakdown, services and prices, notice board, highlights, FAQs, gallery, team and opening hours.
- Booking in four steps: service → date and time (only free slots are shown) → the business's own questions → review.
- *My bookings*: status timeline, live "technician on the way" progress, reschedule requests, cancellation, reviews with photos after a completed job.
- Save businesses and get alerts when they post a notice. Notifications for every booking change.
- A chat assistant that understands Bangla, English and Banglish.

</details>

<details>
<summary><b>Business team</b> (owner, manager, staff, page moderator, analyst)</summary>

- **Dashboard:** today's appointments, pending requests, 7-day performance compared with the week before.
- **Appointments:** confirm, reject, reschedule, assign to a team member, complete; staff leave blocks assignment.
- **Services:** fixed, "starting from", range or "contact for price" pricing, duration, featured services, custom booking-form questions (text, select, date, photo and more).
- **Customers (CRM):** every customer's history, lifetime value, VIP tag and private notes.
- **Reviews:** reply publicly, report abusive reviews, AI-drafted replies.
- **Team and roles:** invite members, give each a role, approve leave.
- **Page design:** theme colour, header style, section order and visibility, notice board, highlights, FAQs, gallery, team showcase, with a preview before publishing.
- **Analytics:** bookings, revenue, completion and cancellation rates, returning customers, ratings, response time; 7/30/90-day ranges.
- **Subscription:** Free / Pro / Business plans, 14-day Pro trial, manual bKash / Nagad / bank payment verified by staff.
- **Verification:** submit documents to get the verified badge and appear publicly.

</details>

<details>
<summary><b>Platform staff</b> (admin, moderator, inspector, support, analyst)</summary>

- **Moderation:** verification queue with a snapshot of the business, document review, approve / reject / ask for more information, reports on businesses, reviews and users, full decision history, AI triage of reports.
- **Inspections:** field visits routed by zone, a checklist, findings, photos and a map route for the day.
- **Administration:** platform analytics, users, role assignment, all businesses (staff can edit them, every edit is logged and can be undone), subscription payments, categories, homepage content, default page look, audit log.

</details>

---

## 📸 Screenshots

All screenshots use the fictional demo data. The interface is in Bangla.

### Public site

| Search | Business page |
|---|---|
| <img src="assets/screenshots/02-search.png" alt="Search page"> | <img src="assets/screenshots/03-business-page.png" alt="Business page (full length)"> |

| Pricing | Login |
|---|---|
| <img src="assets/screenshots/04-pricing.png" alt="Pricing plans"> | <img src="assets/screenshots/05-login.png" alt="Login page"> |

### Customer

| Booking, step 1 | My bookings |
|---|---|
| <img src="assets/screenshots/06-booking.png" alt="Booking flow"> | <img src="assets/screenshots/07-my-bookings.png" alt="My bookings"> |

| Saved businesses | Notifications |
|---|---|
| <img src="assets/screenshots/08-saved.png" alt="Saved businesses"> | <img src="assets/screenshots/09-customer-notifications.png" alt="Customer notifications"> |

### Business workspace

| Dashboard | Appointments |
|---|---|
| <img src="assets/screenshots/10-business-dashboard.png" alt="Business dashboard"> | <img src="assets/screenshots/11-business-bookings.png" alt="Appointments"> |

| Services | Customers (CRM) |
|---|---|
| <img src="assets/screenshots/12-services.png" alt="Services"> | <img src="assets/screenshots/13-customers.png" alt="Customer CRM"> |

| Reviews | Team and roles |
|---|---|
| <img src="assets/screenshots/14-reviews.png" alt="Reviews"> | <img src="assets/screenshots/15-team.png" alt="Team"> |

| Page design | Analytics |
|---|---|
| <img src="assets/screenshots/16-page-design.png" alt="Page design"> | <img src="assets/screenshots/17-analytics.png" alt="Business analytics"> |

| Subscription | Staff: my day |
|---|---|
| <img src="assets/screenshots/18-billing.png" alt="Subscription"> | <img src="assets/screenshots/19-staff-my-day.png" alt="Staff my day"> |

### Moderation and inspection

| Verification queue | Verification review |
|---|---|
| <img src="assets/screenshots/20-moderation-queue.png" alt="Verification queue"> | <img src="assets/screenshots/21-verification-review.png" alt="Verification review"> |

| Reports | Field inspections |
|---|---|
| <img src="assets/screenshots/22-reports.png" alt="Reports"> | <img src="assets/screenshots/23-inspections.png" alt="Inspections"> |

### Administration

| Platform analytics | Users |
|---|---|
| <img src="assets/screenshots/24-admin-dashboard.png" alt="Platform analytics"> | <img src="assets/screenshots/25-admin-users.png" alt="Users"> |

| Roles and permissions | All businesses |
|---|---|
| <img src="assets/screenshots/26-admin-roles.png" alt="Roles"> | <img src="assets/screenshots/27-admin-businesses.png" alt="All businesses"> |

### Mobile

<p>
<img src="assets/screenshots/28-mobile-home.png" alt="Mobile home" width="260">
&nbsp;
<img src="assets/screenshots/29-mobile-business.png" alt="Mobile business page" width="260">
</p>

---

## 🧱 Tech stack and architecture

| Layer | Technology |
|---|---|
| API | ASP.NET Core Web API on **.NET 10**, EF Core 10, Npgsql |
| Database | **PostgreSQL 15+** with `ltree` (zone tree) and `btree_gist`; snake_case naming |
| Auth | JWT access tokens (15 min) + rotating refresh tokens, phone OTP, rate limiting |
| Client | **React 19**, TypeScript, Vite 8, React Router, TanStack Query, **Tailwind CSS v4** |
| AI (optional) | Any OpenAI-compatible API; set up for Groq's free tier |
| File storage | Local disk in development, Supabase Storage in production |
| Hosting | Vercel (client), Render with Docker (API), Supabase (Postgres + Storage) |

```mermaid
flowchart LR
    U[Browser] -->|pages| V[Vercel<br/>React client]
    V -->|/api/* rewrite| R[Render<br/>.NET 10 API]
    R --> P[(Supabase<br/>PostgreSQL)]
    R --> S[(Supabase<br/>Storage: images)]
    R -.optional.-> G[Groq<br/>AI drafts and chat]
    W[UptimeRobot] -->|/health every 5 min| R
```

- **Feature folders** on the API: each module (`Businesses`, `Bookings`, `Moderation`, `Billing`, `Ai`, …) keeps its controller, DTOs and services together.
- **Access control** is checked on the server for every request: a permission catalogue in code (`Access/Catalog.cs`), roles synced to the database on startup, and scope checks for business, platform and zone.
- **Bookings** are serialised per business with a Postgres advisory lock, so two customers can't take the last seat of the same slot.
- **Zones** are one tree stored as `ltree` paths, so "an inspector for Gazipur" covers every upazila and union under it with a single query.
- The client calls the API on the same origin (Vite proxy in development, Vercel rewrites in production), so no CORS setup is needed.

---

## 🛡 Roles and permissions

| Role | Scope | Can do |
|---|---|---|
| Customer | everyone | Search, book, review, save businesses |
| Business owner | business | Everything for that business, including billing and deletion |
| Business manager | business | Everything operational except deletion, verification submit and billing |
| Business staff | business | Assigned bookings, complete jobs, customer notes |
| Page moderator | business | Reply to and report reviews, view bookings |
| Business analyst | business | Read-only bookings, customers and analytics |
| Super admin | platform | Everything |
| Admin | platform | Everything except assigning admins and editing the homepage |
| System moderator | platform | Verification, reports, review moderation, suspensions, inspection requests |
| Inspector | zone | Field inspections in their zone and everything under it |
| Support agent | platform | View users, platform analytics |
| Platform analyst | platform | Read-only businesses and platform analytics |
| Marketer | platform | Campaigns (role exists; screens not built yet) |

---

## 💻 Run locally

**Requirements:** .NET 10 SDK, PostgreSQL 15+ (with the contrib extensions `ltree` and `btree_gist`), Node 24.

```bash
git clone https://github.com/SMHasibHasnain/ServiceHubBD.git
cd ServiceHubBD

# 1. Database
createdb servicehub_dev

# 2. API → http://localhost:5291
cd server
dotnet tool restore
dotnet run --project src/ServiceHub.Api

# 3. Client → http://localhost:5173 (in a second terminal)
cd client
npm install
npm run dev
```

In Development the API migrates the database and seeds roles, permissions, categories, plans, sample zones and a super admin (`01700000000` / `Admin@12345`).

**Want the demo data locally too?** Start the API with the demo seeder switched on:

```bash
Seed__DemoData=true dotnet run --project src/ServiceHub.Api
```

It creates all the [demo accounts](#-demo-accounts) and fictional businesses once, and does nothing on later starts.

Useful links in development:
- API reference (Scalar): http://localhost:5291/scalar
- Health check: http://localhost:5291/health

The database connection is in `server/src/ServiceHub.Api/appsettings.Development.json`. Secrets (`Jwt:SigningKey`, `Ai:ApiKey`) go in `dotnet user-secrets`, never in committed files.

---

## 🚀 Deployment

The live demo runs entirely on free tiers:

| Part | Service | Notes |
|---|---|---|
| Client | **Vercel**, root directory `client` | [`client/vercel.json`](client/vercel.json) forwards `/api/*` to Render and sends every other path to `index.html` |
| API | **Render** Web Service, Docker, root directory `server` | [`server/Dockerfile`](server/Dockerfile); listens on port 8080 |
| Database | **Supabase** PostgreSQL | Use the **session pooler** connection string (Render has no IPv6) |
| Images | **Supabase Storage**, public bucket `uploads` | Render's disk is wiped on every deploy |
| Keep-alive | **UptimeRobot** | Calls `/health` every 5 minutes so the free server doesn't sleep |

API environment variables (note the **double underscore**):

| Variable | Example / purpose |
|---|---|
| `ConnectionStrings__Default` | `Host=…pooler.supabase.com;Port=5432;Database=postgres;Username=postgres.<ref>;Password=…;SSL Mode=Require` |
| `Jwt__SigningKey` | Random, at least 32 bytes (`openssl rand -base64 48`) |
| `Database__MigrateOnStartup` | `true` |
| `Seed__SampleZones` | `true` |
| `Seed__DemoData` | `true` for a demo site, otherwise leave it out |
| `Seed__SuperAdminPhone` / `Seed__SuperAdminPassword` / `Seed__SuperAdminName` | First super admin; remove the password after the first login |
| `Storage__Provider` | `supabase` |
| `Storage__Supabase__Url` / `Storage__Supabase__ServiceKey` | Project URL and `service_role` key |
| `ForwardedHeaders__ForwardLimit` | `2` (Vercel → Render), so rate limits see the real client IP |
| `Ai__ApiKey` | Optional; AI buttons stay hidden without it |

---

## 🗂 Project structure

```
ServiceHubBD/
├── client/                      React 19 + Vite web client
│   ├── src/pages/public/        home, search, business page, booking, login
│   ├── src/pages/me/            customer: bookings, saved, notifications, profile
│   ├── src/pages/business/      business workspace
│   ├── src/pages/platform/      moderation, inspections, administration
│   └── vercel.json              production rewrites
├── server/
│   ├── src/ServiceHub.Api/
│   │   ├── Access/              permission and role catalogue, access checks
│   │   ├── Data/                DbContext, migrations, seeders (incl. DemoSeeder)
│   │   ├── Domain/              entities and enums
│   │   └── Features/            one folder per module
│   ├── tests/                   integration tests (real PostgreSQL)
│   └── Dockerfile
└── assets/screenshots/          images used in this README
```

---

## 🧪 Testing

```bash
cd server
dotnet test
```

The 57 integration tests run the real API against a real PostgreSQL database. Each run creates a database named `servicehub_test_<guid>` and drops it afterwards. Set `SERVICEHUB_TEST_PG` to use a different server.

Client checks:

```bash
cd client
npm run typecheck
npm run build
```

---

## 🗺 Status and roadmap

**Built:** OTP auth, workspaces and role-based access, onboarding and verification, services with custom booking forms, availability and the booking state machine, CRM, reviews and reports, team and leave, zone-routed moderation and inspections, notifications and audit log, analytics for every workspace, subscriptions (phase 1), public page customisation, AI drafts and the chat assistant.

**Next:** verification-document uploads, an online payment gateway, real SMS and email, booking reminders, smarter search (`pg_trgm` and a Banglish synonym list), and screens for the marketing workspace.

---

<div align="center">

Made by **S. M. Hasib Hasnain** · [GitHub](https://github.com/SMHasibHasnain)

</div>

---

Built by [S M Hasib Hasnain](https://hasibhasnain.com) — junior backend developer in Dhaka.
More of my writing: [hasibhasnain.com/writing](https://hasibhasnain.com/writing/)
