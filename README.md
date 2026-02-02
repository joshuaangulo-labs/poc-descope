# POC: Descope Authentication with Role-Based Routing

Proof of concept demonstrating Descope as a managed OIDC provider with role-based routing to separate ASP.NET Core applications (per ADR.001).

## Architecture

```
PublicSite (HTML/JS)  →  Descope Login  →  JWT role check  →  Route to app
                                                               ├── CreatorApp     (:5011)
                                                               ├── BeneficiaryApp (:5021)
                                                               └── AdminApp       (:5031)
```

- **PublicSite**: Static HTML/JS with embedded Descope web component
- **CreatorApp / BeneficiaryApp / AdminApp**: ASP.NET Core Razor Pages apps that validate the JWT and enforce role-based access
- **Shared**: Class library with common JWT bearer auth configuration

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- Python 3 (for static file serving) or Node.js (`npx serve`)
- A Descope account (free tier covers up to 7,500 MAU)

## Descope Setup

1. Sign up at [app.descope.com](https://app.descope.com) and note your **Project ID** from Project Settings.

2. Navigate to **Authorization > RBAC** and create three roles:
   - `creator`
   - `beneficiary`
   - `admin`

3. Navigate to **Users** and create three test users, assigning one role to each:
   - `creator@test.com` → `creator`
   - `beneficiary@test.com` → `beneficiary`
   - `admin@test.com` → `admin`

4. (Optional) Configure a JWT template under **Project Settings > JWT Templates** to include custom claims: `userType`, `subscriptionTier`, `linkedCreatorId`.

## Configuration

Replace `YOUR_PROJECT_ID` with your Descope Project ID in these files:

| File | Location |
|---|---|
| `src/PublicSite/index.html` | `PROJECT_ID` constant (line 22) |
| `src/CreatorApp/appsettings.json` | `Descope.ProjectId` |
| `src/BeneficiaryApp/appsettings.json` | `Descope.ProjectId` |
| `src/AdminApp/appsettings.json` | `Descope.ProjectId` |

## Running Locally

Trust the .NET dev HTTPS certificate (one-time):

```bash
dotnet dev-certs https --trust
```

Start all four processes (each in a separate terminal):

```bash
# Public site (static file server)
cd src/PublicSite && python3 -m http.server 5000

# .NET apps
dotnet run --project src/CreatorApp
dotnet run --project src/BeneficiaryApp
dotnet run --project src/AdminApp
```

Open [http://localhost:5000](http://localhost:5000) in your browser.

## Testing the Flow

1. Sign in with a test user via the Descope login component.
2. After authentication, the public site reads the JWT `roles` claim and redirects to the matching app.
3. The .NET app receives the token, sets an HttpOnly session cookie, and displays a protected page with all JWT claims.
4. Verify role enforcement by trying to directly access an app you don't have the role for — it should return 401.

## Token Flow

```
Browser → PublicSite (login via Descope web component)
       → Descope returns JWT with roles claim
       → JS reads roles, redirects to https://localhost:{port}/auth/callback#token={jwt}
       → Callback page (served by .NET app) reads fragment client-side
       → POSTs token to /auth/set-session (same-origin)
       → Server sets HttpOnly cookie
       → Redirects to / (protected Razor page)
```

The token is passed via URL fragment (`#token=...`), which is never sent to the server in the HTTP request, reducing token leakage risk in logs.

## Project Structure

```
poc-descope/
├── poc-descope.slnx
└── src/
    ├── PublicSite/                  # Plain HTML/JS
    │   ├── index.html               # Descope login + role routing
    │   └── styles.css
    ├── Shared/                      # Shared class library
    │   └── DescopeAuthExtensions.cs # JWT bearer config, role claim mapping
    ├── CreatorApp/                  # https://localhost:5011
    ├── BeneficiaryApp/              # https://localhost:5021
    └── AdminApp/                    # https://localhost:5031
```

## Notes

- Descope session tokens are short-lived by default (~10 minutes). Extend the duration in Descope Console under **Project Settings > Session Management** for easier testing.
- The exact format of the `roles` claim in Descope's JWT may vary. If role-based authorization doesn't work, inspect the JWT at [jwt.io](https://jwt.io) and adjust the claim mapping in `DescopeAuthExtensions.cs`.
- This POC uses localhost with separate ports. In production, apps would be on subdomains sharing a cookie domain (`.legacygifts.com`).
