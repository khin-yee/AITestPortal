# ProductCrudSolution

A complete **Product CRUD** application built with **.NET 8**, **ASP.NET Core Web API**, **Blazor Web App (InteractiveServer)**, **Entity Framework Core**, and **PostgreSQL**.

---

## Architecture

```
ProductCrud.Blazor  (UI)
        ↓ HTTP
ProductCrud.API     (Controllers, Swagger, CORS, DI)
        ↓
ProductCrud.Service (Business logic, DTO mapping)
        ↓
ProductCrud.Infrastructure (Repositories, EF Core)
        ↓
PostgreSQL

ProductCrud.Domain  (Entities, DTOs, Interfaces — no dependencies)
```

## Technologies

| Technology | Purpose |
|---|---|
| .NET 8 | Runtime |
| ASP.NET Core Web API | REST API |
| Blazor Web App (Server) | UI |
| Entity Framework Core 8 | ORM |
| Npgsql | PostgreSQL provider |
| Swagger / Swashbuckle | API documentation |

---

## Project Structure

```
ProductCrudSolution/
├── ProductCrud.Domain/         # Entities, DTOs, Interfaces
├── ProductCrud.Service/        # Business logic
├── ProductCrud.Infrastructure/ # EF Core, Repositories
├── ProductCrud.API/            # REST API (port 5000)
└── ProductCrud.Blazor/         # Blazor UI (port 5001)
```

---

## Database Setup

### 1. Install PostgreSQL

Download from https://www.postgresql.org/download/

### 2. Update connection string

Edit `ProductCrud.API/appsettings.json`:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=ProductCrudDb;Username=postgres;Password=YOUR_PASSWORD"
  }
}
```

### 3. Run EF Core migrations

```bash
dotnet ef migrations add InitialCreate \
  --project ProductCrud.Infrastructure \
  --startup-project ProductCrud.API

dotnet ef database update \
  --project ProductCrud.Infrastructure \
  --startup-project ProductCrud.API
```

---

## Authentication (Auth0)

The portal and API are protected with Auth0:

- **Blazor UI** — OpenID Connect login with cookie session
- **Web API** — JWT Bearer token validation

All product pages require login. Configure Auth0 before running:

See **[AUTH0_SETUP.md](AUTH0_SETUP.md)** for dashboard setup, User Secrets, and testing steps.

---

## Running the Application

### Restore & Build

```bash
dotnet restore
dotnet build
```

### Run the API (Terminal 1)

```bash
dotnet run --project ProductCrud.API
```

API runs at: **http://localhost:5000**

### Run the Blazor UI (Terminal 2)

```bash
dotnet run --project ProductCrud.Blazor
```

Blazor runs at: **http://localhost:5001**

---

## Swagger

Open: **http://localhost:5000/swagger**

---

## API Endpoints

| Method | Route | Description |
|---|---|---|
| GET | /api/products | Get all products (requires auth) |
| GET | /api/products/{id} | Get product by ID (requires auth) |
| POST | /api/products | Create a new product (requires auth) |
| PUT | /api/products/{id} | Update a product (requires auth) |
| DELETE | /api/products/{id} | Delete a product (requires auth) |

### Response envelope

```json
{ "success": true, "data": { ... } }
{ "success": false, "message": "Product not found." }
```

---

## CRUD Workflow

```
Create Product  →  /products/create
View Products   →  /products
View Details    →  /products/{id}
Edit Product    →  /products/edit/{id}
Delete Product  →  Confirm dialog on list or detail page
```

---

## Project Dependencies

```
ProductCrud.Service       → ProductCrud.Domain
ProductCrud.Infrastructure → ProductCrud.Domain
ProductCrud.API           → ProductCrud.Domain + Service + Infrastructure
ProductCrud.Blazor        → ProductCrud.Domain (HTTP to API only)
```
