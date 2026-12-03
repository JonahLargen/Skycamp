# Skycamp

<div align="center">

**A modern, cloud-native project management platform built with .NET 9 and Blazor**

*Demonstrating enterprise-grade architecture patterns, distributed systems design, and cloud-ready infrastructure*

[![.NET 9](https://img.shields.io/badge/.NET-9.0-512BD4?style=flat&logo=dotnet)](https://dotnet.microsoft.com/)
[![Blazor](https://img.shields.io/badge/Blazor-Server-512BD4?style=flat&logo=blazor)](https://dotnet.microsoft.com/apps/aspnet/web-apps/blazor)
[![Aspire](https://img.shields.io/badge/Aspire-Cloud--Native-0078D4?style=flat)](https://aspire.dev/)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)

</div>

---

## 🎯 Motivation

Skycamp aims to address the challenges faced by starting a distributed web application from scratch in .NET. It provides a solid foundation for developers to learn and implement best practices in building scalable, maintainable, and secure applications using modern .NET technologies. It is a clone of popular project management tool basecamp.

### What Makes Skycamp Special

- **Production-Ready Architecture**: Implements industry-standard patterns including CQRS, Vertical Slice Architecture, and Outbox Pattern
- **Cloud-Native by Design**: Built with .NET Aspire for seamless orchestration and observability across distributed services
- **Real-Time Capabilities**: SignalR integration for live updates and collaborative features
- **Enterprise Security**: OAuth 2.0 / OpenID Connect, role-based access control, and secure API authentication
- **Developer Experience**: Comprehensive observability, health checks, and development tooling through Aspire Dashboard

---

## 📸 Screenshots

### Aspire Dashboard - Resource Graph View
![Aspire Dashboard Graph](.github/internal/skycamp_aspire_graph.png)
*Visual dependency graph showing service orchestration and resource connections*

### Aspire Dashboard - Table View
![Aspire Dashboard Table](.github/internal/skycamp_aspire_table.png)
*Comprehensive table view of all services, containers, and health status*

### Workspaces Overview
![Workspaces](.github/internal/skycamp_workspaces.png)
*Organize projects into logical workspaces with role-based access control*

### Projects Dashboard
![Projects](.github/internal/skycamp_projects.png)
*Project management dashboard with deadlines and status tracking*

### Project Landing Page
![Project Landing](.github/internal/skycamp_project_landing.png)
*Clean, modern UI built with Fluent Design principles*

### Live Activity Feed
![Live Feed](.github/internal/skycamp_live_feed.png)
*Real-time activity updates with SignalR integration*

### Todo Management
![Todo Management](.github/internal/skycamp_project_todo.png)
*Task tracking with real-time updates and validation*

### Project Settings
![Project Edit](.github/internal/skycamp_project_edit.png)
*Comprehensive project configuration with role-based access control*

> 📚 **See more screenshots** in the [complete gallery](docs/gallery.md)

---

## 🏗️ Architecture & Design Decisions

### Architectural Patterns

#### 1. **Vertical Slice Architecture**
Rather than organizing code by technical layers (Controllers, Services, Repositories), Skycamp uses vertical slices where each feature contains all the code it needs. This approach:
- Reduces coupling between features
- Makes it easier to understand the full scope of a feature
- Enables independent feature development and testing
- Simplifies onboarding for new developers

```
Features/
├── ProjectManagement/
│   ├── CreateProject/
│   │   ├── Shared/              # Business logic and domain
│   │   └── V1/                  # API endpoint implementation
│   ├── UpdateProject/
│   └── GetProjectById/
```

#### 2. **CQRS (Command Query Responsibility Segregation)**
Commands and queries are separated for better scalability and maintainability:
- **Commands**: Modify state, handled through FastEndpoints with validation
- **Queries**: Read-only operations, optimized separately
- **Middleware Pipeline**: Custom middleware for tracing, logging, and validation

#### 3. **Outbox Pattern for Reliable Messaging**
Ensures reliable event publishing in distributed scenarios:
- Events are persisted to the database within the same transaction as business data
- Background job (Hangfire) publishes messages to Azure Service Bus
- Guarantees at-least-once delivery semantics
- Prevents data inconsistency between database and message bus

#### 4. **Service Mesh with .NET Aspire**
Aspire orchestrates the entire distributed application:
- **Service Discovery**: Automatic endpoint resolution between services
- **Health Checks**: Monitors application and infrastructure health
- **Observability**: Distributed tracing, metrics, and structured logging with OpenTelemetry
- **Resource Management**: Manages databases, caches, and message brokers as first-class resources

### Infrastructure Components

| Component | Purpose | Technology |
|-----------|---------|------------|
| **Web Frontend** | Interactive UI for project management | Blazor Server with Fluent UI |
| **API Service** | RESTful API with versioning support | FastEndpoints, ASP.NET Core |
| **Database** | Persistent storage with full ACID compliance | SQL Server with Entity Framework Core |
| **Cache** | Distributed caching and output caching | Redis with Aspire integration |
| **Message Bus** | Asynchronous event-driven communication | Azure Service Bus (with emulator support) |
| **Background Jobs** | Scheduled tasks and async processing | Hangfire |
| **Real-Time Hub** | WebSocket connections for live updates | SignalR |

---

## 🚀 Key Technologies

### Core Stack
- **.NET 9**: Latest LTS version with performance improvements
- **Blazor Server**: Component-based UI framework with server-side rendering
- **FastEndpoints**: High-performance, REPR pattern alternative to MVC controllers
- **Entity Framework Core 9**: Modern ORM with advanced query capabilities and migrations

### Cloud & Infrastructure
- **.NET Aspire**: Cloud-native orchestration and observability platform
- **Azure Service Bus**: Enterprise message broker with pub/sub patterns
- **Redis**: In-memory data structure store for caching and session management
- **SQL Server**: Enterprise-grade relational database

### Development & Tooling
- **OpenTelemetry**: Distributed tracing and observability
- **Serilog**: Structured logging with multiple sinks
- **FluentValidation**: Type-safe validation with fluent API
- **Hangfire**: Background job processing with persistent storage
- **SignalR**: Real-time bidirectional communication

### Security & Authentication
- **Keycloak**: OAuth 2.0 / OpenID Connect identity provider for local development
- **ASP.NET Core Identity**: User management and role-based authorization
- **JWT Bearer Authentication**: Secure API authentication with token validation

### UI Framework
- **Microsoft Fluent UI**: Enterprise design system for Blazor
- **FluentUI Icons & Emoji**: Comprehensive icon library

---

## 🎨 Key Features

### Project Management
- **Workspaces**: Organize projects into logical groupings
- **Projects**: Track project details, deadlines, and team members
- **Todos**: Task management with real-time updates
- **Activity Feed**: Live stream of project events and updates
- **Role-Based Access**: Granular permissions at workspace and project levels

### Real-Time Collaboration
- Live activity updates via SignalR
- Instant notifications for project changes
- Collaborative task management

### Developer Features
- API versioning (v1, v2) with Swagger documentation
- Comprehensive health checks
- Distributed tracing across services
- Structured logging with correlation IDs
- Background job dashboard (Hangfire)

---

## 🛠️ Quick Start Guide

Skycamp requires several prerequisites to run locally, as it is a full-stack application. Follow the steps below to get started.

### Prerequisites

- **.NET 10 SDK** ([Download](https://dotnet.microsoft.com/download/dotnet/10.0))
- **Docker Desktop** ([Download](https://www.docker.com/products/docker-desktop))
- **Visual Studio 2026** or **VS Code** with C# Dev Kit
  - Workload: ASP.NET and web development with Aspire support
- **SQL Server Management Studio** (optional, for database management)

### Quick Start

1. **Clone the Repository**
   ```bash
   git clone https://github.com/JonahLargen/Skycamp.git
   cd Skycamp
   ```

2. **Start Docker Desktop**
   - Ensure Docker is running before launching the application
   - Aspire will automatically provision required containers (SQL Server, Redis, Service Bus, Keycloak)

3. **Run the Application**

   Open `Skycamp.slnx` in Visual Studio and:
   - Set `Skycamp.AppHost` as the startup project
   - Press F5 or click "Start"
   - The Aspire Dashboard will open automatically

   **Or via CLI:**
   ```bash
   # Once per machine. Alternatively run with --launch-profile http.
   dotnet dev-certs https --trust
   cd src/Skycamp.AppHost
   dotnet run
   ```

4. **Access the Application**

   - **Aspire Dashboard**: Automatically opens in your browser
   - **Web Frontend**: Navigate to the webfrontend URL from Aspire Dashboard
   - **API Swagger**: Navigate to API service URL from Aspire Dashboard, add /swagger to the URL

### Usage

The `migrations` project applies EF Core migrations on every start. In Development it also adds sample workspaces, projects and todos for three local users and an administrator. The users are defined in [`skycamp-realm.json`](src/Skycamp.AppHost/Keycloak/skycamp-realm.json), which is imported when the Keycloak container is created.

| User | Password | Workspaces |
|------|----------|------------|
| `admin` | `admin-dev-password` | none, but opens the Hangfire dashboard |
| `alice` | `alice-dev-password` | Product Studio, Facilities |
| `bob` | `bob-dev-password` | Product Studio |
| `carol` | `carol-dev-password` | Product Studio, Facilities |

1. Click "Login" on the home page and sign in as one of these users
2. Go to "Workspaces" and select a workspace (the selection shows in the bottom left)
3. Navigate to projects and open one to see its todos and activity

The Hangfire dashboard is linked on the `apiservice` resource in the Aspire dashboard and asks for a sign-in.

Outside Development, the API and the web app encrypt their data protection keys and do not start without a certificate. Set `DataProtection:CertificatePath` to a PKCS#12 file and `DataProtection:CertificatePassword` if it has a password. During a rotation, `DataProtection:PreviousCertificatePath` and `DataProtection:PreviousCertificatePassword` name the old one.

Container passwords and client secrets are generated on the first run and stored in the AppHost user secrets. The database and Redis keep their data in Docker volumes; set `PersistData=false` to run without them.

### Identity Provider Settings

The web app and the API use standard OpenID Connect and JWT bearer authentication, configured by the `Authentication` section that the AppHost supplies: `Authority` and `Audience` for both, plus `LoginProvider`, `ClientId`, `ClientSecret`, `ServiceClientId` and `ServiceClientSecret` for the web app. The service client uses the client credentials grant, and its access tokens need `user-sync` in the `roles` claim (`RoleClaimType` on the API).

---

## 🧪 Testing

The project supports unit and integration tests using Aspire's testing framework:

```bash
dotnet test --filter-not-trait Category=EndToEnd
```

The end-to-end tests start the AppHost on throwaway containers and drive the installed Google Chrome:

```bash
dotnet test --project tests/Skycamp.EndToEndTests
```

---

## 🔒 Security Considerations

- **OAuth 2.0 / OpenID Connect**: Industry-standard authentication
- **JWT Bearer Tokens**: Secure API authentication with signature validation
- **Role-Based Authorization**: Granular access control at multiple levels
- **Secure Configuration**: User secrets for sensitive data, never in source control
- **SQL Injection Prevention**: EF Core parameterized queries
- **HTTPS Enforcement**: TLS/SSL for all communications
- **CORS Configuration**: Restricted cross-origin requests

---

## 🚦 Observability & Monitoring

### Distributed Tracing
- OpenTelemetry integration across all services
- Correlation IDs for request tracking
- Custom activity sources for business operations

### Logging
- Structured logging with Serilog
- Multiple sinks (Console, OpenTelemetry)
- Sensitive data masking with Destructurama

### Health Checks
- Liveness and readiness probes
- Database connectivity checks
- External service dependency checks
- Exposed at `/health` endpoint

### Metrics
- Service performance metrics
- Infrastructure metrics (CPU, memory, network)
- Custom business metrics
- Available in Aspire Dashboard

---

## 🏆 Architectural Highlights

This project demonstrates several advanced patterns and practices:

1. **Event-Driven Architecture**: Loose coupling between services via Azure Service Bus
2. **Domain-Driven Design**: Rich domain models with encapsulation
3. **Repository Pattern**: Abstracted data access with EF Core
4. **Unit of Work**: Transactional consistency across operations
5. **Specification Pattern**: Reusable query logic
6. **Middleware Pipeline**: Cross-cutting concerns (logging, tracing, validation)
7. **Dependency Injection**: Constructor injection throughout
8. **API Versioning**: Supporting multiple API versions simultaneously
9. **Output Caching**: Redis-based distributed caching
10. **Background Processing**: Decoupled async operations with Hangfire

---

## 📚 Learning Resources

To understand the patterns and technologies used:

- [.NET Aspire Documentation](https://learn.microsoft.com/dotnet/aspire)
- [FastEndpoints Documentation](https://fast-endpoints.com/)
- [Vertical Slice Architecture](https://www.jimmybogard.com/vertical-slice-architecture/)
- [Outbox Pattern](https://microservices.io/patterns/data/transactional-outbox.html)
- [CQRS Pattern](https://martinfowler.com/bliki/CQRS.html)

---

## 🤝 Contributing

Thank you for considering contributing to Skycamp! Contributions are welcome and appreciated. Please follow these steps:
1. Fork the repository
2. Create a new branch for your feature or bugfix
3. Make your changes with clear commit messages
4. Submit a pull request describing your changes

---

## 📝 License

This project is licensed under the MIT License - see the [LICENSE](LICENSE) file for details.

---

<div align="center">

**⭐ If you find this project helpful, please consider giving it a star! ⭐**

Built with ❤️ using .NET 9 and Aspire

</div>
