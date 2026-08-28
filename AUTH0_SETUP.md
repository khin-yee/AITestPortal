# Auth0 Setup Guide

This guide explains how to configure Auth0 for the ProductCrud portal (Blazor) and API.

---

## Architecture

| App | Port | Auth mechanism |
|---|---|---|
| `ProductCrud.Blazor` | 5001 | OpenID Connect + Cookie session |
| `ProductCrud.API` | 5000 | JWT Bearer token validation |

Flow:

```text
User → Login page → Auth0 → Callback → Blazor cookie session
Blazor → API calls with Bearer access token → JWT validation
```

---

## 1. Auth0 Dashboard — Create an API

1. Go to [Auth0 Dashboard](https://manage.auth0.com/) → **Applications** → **APIs** → **Create API**.
2. Configure:
   - **Name:** ProductCrud API
   - **Identifier (Audience):** `https://productcrud-api`
   - **Signing Algorithm:** RS256
3. Save the **Identifier** — this is your `Audience`.

Optional (for future RBAC):
- Enable RBAC
- Add permissions such as `read:products`, `write:products`, `admin:access`

---

## 2. Auth0 Dashboard — Create a Web Application

1. **Applications** → **Create Application**.
2. Choose **Regular Web Applications**.
3. Configure **Settings**:

| Field | Value |
|---|---|
| Allowed Callback URLs | `http://localhost:5001/callback` |
| Allowed Logout URLs | `http://localhost:5001/` |
| Allowed Web Origins | `http://localhost:5001` |

4. Copy **Domain**, **Client ID**, and **Client Secret**.

For production, add your production URLs to the same fields.

### Authorize the application for the API (required)

This step prevents: *Client is not authorized to access resource server*.

1. **Applications** → select your **Regular Web Application**.
2. Open the **APIs** tab.
3. Find **ProductCrud API** (`https://productcrud-api`).
4. Click **Authorize** (or toggle it on).

Alternatively:

1. **Applications** → **APIs** → select **ProductCrud API**.
2. Open **Application Authorization** (or **Machine To Machine Applications**).
3. Enable your Regular Web Application for this API.

The **Audience** in `appsettings.json` must exactly match the API **Identifier**.

### Enable custom login (Resource Owner Password Grant)

The portal uses a **custom login page** (not Auth0 Universal Login). Auth0 validates email/password via the backend token API.

1. **Applications** → your **Regular Web Application** → **Settings**.
2. Scroll to **Advanced Settings** → **Grant Types**.
3. Enable **Password**.
4. Save changes.
5. **Authentication** → **Database** → ensure **Username-Password-Authentication** is enabled.
6. Create a test user under **User Management** → **Users** if needed.

Set `Connection` in `appsettings.json` to match your Auth0 database connection name (default: `Username-Password-Authentication`).

> **Note:** Password grant is intended for trusted first-party apps with a custom login UI. Do not expose the client secret in browser code.

---

## 3. Local Configuration

### Non-sensitive values (`appsettings.json`)

Both projects already contain placeholders:

```json
"Auth0": {
  "Domain": "YOUR_AUTH0_DOMAIN",
  "ClientId": "YOUR_CLIENT_ID",
  "ClientSecret": "",
  "Audience": "https://productcrud-api"
}
```

Replace `YOUR_AUTH0_DOMAIN` with your tenant domain (e.g. `dev-abc123.us.auth0.com`).

### Client Secret (User Secrets — recommended for local dev)

**Blazor:**

```bash
dotnet user-secrets set "Auth0:Domain" "YOUR_TENANT.us.auth0.com" --project ProductCrud.Blazor
dotnet user-secrets set "Auth0:ClientId" "YOUR_CLIENT_ID" --project ProductCrud.Blazor
dotnet user-secrets set "Auth0:ClientSecret" "YOUR_CLIENT_SECRET" --project ProductCrud.Blazor
dotnet user-secrets set "Auth0:Audience" "https://productcrud-api" --project ProductCrud.Blazor
```

**API:**

```bash
dotnet user-secrets set "Auth0:Domain" "YOUR_TENANT.us.auth0.com" --project ProductCrud.API
dotnet user-secrets set "Auth0:Audience" "https://productcrud-api" --project ProductCrud.API
```

The API does not need `ClientSecret` for JWT validation.

---

## 4. Environment Variables (Staging / Production)

| Variable | Blazor | API |
|---|---|---|
| `Auth0__Domain` | Required | Required |
| `Auth0__ClientId` | Required | Optional |
| `Auth0__ClientSecret` | Required | Not needed |
| `Auth0__Audience` | Required | Required |

Never commit real secrets to source control.

---

## 5. Run the Application

```bash
# Terminal 1 — API
dotnet run --project ProductCrud.API

# Terminal 2 — Blazor
dotnet run --project ProductCrud.Blazor
```

Open `http://localhost:5001` — you should be redirected to the Login page.

---

## 6. Test Checklist

| # | Scenario | Expected |
|---|---|---|
| 1 | Open portal while logged out | Redirect to `/login` |
| 2 | Click **Continue with Auth0** | Auth0 login → redirect to Products |
| 3 | Click **Logout** | Auth0 logout → back to login/home |
| 4 | Access `/products` while logged out | Redirect to login |
| 5 | Call `GET /api/products` without token | `401 Unauthorized` |
| 6 | Call API with invalid token | `401 Unauthorized` |
| 7 | Admin-only resource (future) | `403 Forbidden` |

### Test API with Swagger

1. Log in via Blazor and copy the access token from browser dev tools (Application → Cookies → inspect auth cookie tokens), **or** use Auth0 Test tab to generate a token.
2. Open `http://localhost:5000/swagger`.
3. Click **Authorize**, enter `Bearer {your_token}`.
4. Call `GET /api/products`.

---

## 7. Authorization Policies (Future)

The solution includes a placeholder policy:

```csharp
options.AddPolicy("AdminOnly", policy =>
    policy.RequireClaim("permissions", "admin:access"));
```

To use it:
1. Create permissions in Auth0 API.
2. Assign permissions to users/roles.
3. Add `[Authorize(Policy = "AdminOnly")]` to protected endpoints/pages.

---

## 8. Troubleshooting

| Problem | Likely cause |
|---|---|
| `Client is not authorized to access resource server` | Web app not authorized for the API — see §2 **Authorize the application for the API** |
| Redirect loop on login | Callback URL mismatch in Auth0 app settings |
| API returns 401 after login | Audience not configured or token not forwarded |
| `Invalid issuer` on API | Domain mismatch between Blazor/API config |
| Logout does not clear Auth0 session | Logout URL not in Auth0 Allowed Logout URLs |
| Products load fails after login | API not running or CORS origin mismatch |

---

## 9. Security Reminders

- Use HTTPS in production.
- Store `ClientSecret` in User Secrets (dev) or a secret manager (prod).
- Never log access tokens or client secrets.
- Do not disable JWT validation or certificate checks.
