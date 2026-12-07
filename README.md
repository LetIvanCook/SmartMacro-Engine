# SmartMacro Engine — Constraint-Based Nutritional Optimization API

![.NET](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet&logoColor=white)
![C#](https://img.shields.io/badge/C%23-14-239120?logo=csharp&logoColor=white)
![SQL Server](https://img.shields.io/badge/SQL_Server-CC2927?logo=microsoftsqlserver&logoColor=white)
![Google OR-Tools](https://img.shields.io/badge/Google_OR--Tools-GLOP_Solver-4285F4?logo=google&logoColor=white)
![License](https://img.shields.io/badge/License-MIT-yellow)

**SmartMacro Engine** là hệ thống Backend API cung cấp giải pháp tối ưu hóa dinh dưỡng tự động cho người tập thể hình. Điểm nhấn cốt lõi của dự án là sử dụng thuật toán **Quy hoạch tuyến tính (Linear Programming)** thông qua bộ giải **Google OR-Tools GLOP** để tự động tính toán khối lượng (gram) chính xác của từng loại thực phẩm — dựa trên mục tiêu Macro hàng ngày (Protein, Carbs, Fat, Kcal) và lượng tồn kho thực tế của người dùng — nhằm tối thiểu hóa sai lệch dinh dưỡng và lãng phí thực phẩm.

---

## 📌 Tính Năng Chính

- **Algorithmic Meal Optimization** — Giải bài toán tối ưu ràng buộc bằng Linear Programming (GLOP Solver) để phân bổ khẩu phần ăn tối ưu từ kho nguyên liệu thực tế.
- **Dynamic Workload Adaptation** — Tự động điều chỉnh mục tiêu Carb/Protein/Fat dựa trên chu kỳ tập luyện (Push / Pull / Legs / Rest) thông qua bảng `macro_adjustment_rules`.
- **JWT Authentication** — Xác thực người dùng bằng JSON Web Tokens với mật khẩu được mã hóa BCrypt.
- **Chunky Dashboard API** — Endpoint tổng hợp trả về toàn bộ dữ liệu Dashboard trong MỘT response duy nhất, sử dụng truy vấn song song (`Task.WhenAll`) để tối ưu hiệu năng.
- **Automated Unit Testing** — Các thuật toán cốt lõi được kiểm thử kỹ lưỡng bằng xUnit với phương pháp Equivalence Partitioning và Boundary Value Analysis.

---

## 💻 Tech Stack

| Layer | Technology |
|---|---|
| **Framework** | .NET 10 / C# Web API |
| **Database ORM** | Entity Framework Core 10 (Code-First Migrations) |
| **Database Engine** | SQL Server (via SQL Server Express / SSMS) |
| **Security** | JWT (JSON Web Tokens) & BCrypt Password Hashing |
| **Algorithm Engine** | Google.OrTools — GLOP Linear Solver |
| **Object Mapping** | AutoMapper |
| **API Documentation** | Swashbuckle (Swagger UI) |
| **Testing** | xUnit, Moq, FluentAssertions, Coverlet (Code Coverage) |
| **CI/CD** | GitHub Actions (.NET 10 Build → Test → Coverage Report) |

---

## 🚀 Getting Started (Setup cho Dev mới)

### Yêu cầu
- .NET 10 SDK
- SQL Server Express (hoặc bất kỳ SQL Server instance nào)
- `dotnet-ef` tool (đã có trong `dotnet-tools.json` — tự động restore)

### Các bước

```bash
# 1. Clone repo
git clone https://github.com/LetIvanCook/SmartMacro-Engine.git
cd SmartMacro-Engine

# 2. Restore tools (.NET local tools — bao gồm dotnet-ef)
dotnet tool restore

# 3. Cấu hình connection string
# Sửa Server= trong SmartMacro.Api/appsettings.json cho phù hợp môi trường của bạn.
# Mặc định: Server=.\SQLEXPRESS;Database=SmartMacroEngine

# 4. Tạo database từ migrations (không cần chạy SQL script thủ công)
dotnet tool run dotnet-ef database update --project SmartMacro.Api --startup-project SmartMacro.Api

# 5. Chạy API
dotnet run --project SmartMacro.Api
```

> **Lưu ý:** Sau bước 4, database sẽ được tạo hoàn chỉnh gồm tất cả bảng, index,
> và constraint. Không cần script SQL bổ sung. Nếu có migration mới sau khi pull code,
> chạy lại lệnh `database update` là đủ.

---

## 🏗️ Kiến Trúc Hệ Thống

Dự án tuân thủ nghiêm ngặt **kiến trúc phân lớp (Layered Architecture)** với Dependency Injection xuyên suốt:

```mermaid
graph TD
    Client["🌐 Client (HTTP Request)"]

    subgraph API["SmartMacro.Api"]
        direction TB

        subgraph Presentation["Presentation Layer"]
            AuthCtrl["AuthController<br/><i>register · login</i>"]
            DashCtrl["DashboardController<br/><i>🔒 JWT Protected</i>"]
            UserCtrl["UsersController<br/><i>🔒 JWT Protected</i>"]
        end

        subgraph Business["Business Logic Layer"]
            AuthSvc["AuthService<br/><i>BCrypt · JWT Generation</i>"]
            DashSvc["DashboardService<br/><i>Concurrent Queries · AutoMapper</i>"]
            UserSvc["UserService<br/><i>CRUD Operations</i>"]
            Engine["MacroOptimizationEngine<br/><i>Google OR-Tools GLOP Solver</i>"]
        end

        subgraph Data["Data Access Layer"]
            DbCtx["SmartMacroDbContext<br/><i>EF Core 10 · Fluent API</i>"]
        end
    end

    DB[("SQL Server<br/>SmartMacroEngine")]

    Client --> AuthCtrl
    Client --> DashCtrl
    Client --> UserCtrl

    AuthCtrl --> AuthSvc
    DashCtrl --> DashSvc
    UserCtrl --> UserSvc
    DashSvc --> Engine

    AuthSvc --> DbCtx
    DashSvc --> DbCtx
    UserSvc --> DbCtx

    DbCtx --> DB

    style Presentation fill:#4A90D9,color:#fff
    style Business fill:#7B68EE,color:#fff
    style Data fill:#2E8B57,color:#fff
    style DB fill:#CC2927,color:#fff
    style Engine fill:#F4A460,color:#000
```

---

## 📂 Cấu Trúc Dự Án

```
SmartMacro-Engine/
├── SmartMacro.Api/                  # Main API Project
│   ├── Controllers/                 # Presentation Layer — API Routing
│   │   ├── AuthController.cs        #   POST register, login
│   │   ├── DashboardController.cs   #   GET  dashboard (JWT protected)
│   │   └── UsersController.cs       #   GET, PUT, DELETE user (JWT protected)
│   ├── DTOs/                        # Data Transfer Objects
│   │   ├── AuthDTOs.cs              #   Register/Login request & response
│   │   ├── DashboardDTOs.cs         #   Composite Dashboard response
│   │   └── UserDTOs.cs              #   User detail & update DTOs
│   ├── Engines/                     # Algorithm Engine
│   │   ├── IMacroOptimizationEngine.cs
│   │   ├── MacroOptimizationEngine.cs  # LP Solver (Google OR-Tools GLOP)
│   │   └── OptimizationResult.cs
│   ├── Interfaces/                  # Service Contracts
│   │   ├── IAuthService.cs
│   │   ├── IDashboardService.cs
│   │   └── IUserService.cs
│   ├── Models/                      # EF Core Entities & DbContext
│   │   ├── SmartMacroDbContext.cs    #   11 Entities · Fluent API Config
│   │   ├── User.cs
│   │   ├── Food.cs
│   │   ├── DailyTarget.cs
│   │   ├── UserFoodInventory.cs
│   │   ├── MealLog.cs
│   │   └── ...                      #   + 6 more entity files
│   ├── Profiles/                    # AutoMapper Profiles
│   ├── Services/                    # Business Logic Implementation
│   │   ├── AuthService.cs           #   BCrypt hashing · JWT generation
│   │   ├── DashboardService.cs      #   Task.WhenAll concurrent queries
│   │   └── UserService.cs           #   User CRUD wrapper
│   ├── Program.cs                   # Application entry point & DI config
│   ├── appsettings.json             # Connection string & JWT config
│   └── SmartMacro.Api.csproj
│
├── SmartMacro.Tests/                # Unit Test Project (xUnit)
│   ├── AuthServiceTests.cs          #   Auth logic verification
│   ├── DashboardServiceTests.cs     #   EF InMemory + AutoMapper tests
│   ├── Engines/
│   │   └── MacroOptimizationEngineTests.cs  # EP & BVA test cases
│   └── SmartMacro.Tests.csproj
│
├── .github/workflows/
│   └── dotnet-ci.yml                # CI: Build → Test → Coverage Report
├── SmartMacroEngine.slnx            # Solution file
└── README.md
```

---

## 🚀 Getting Started

### Yêu Cầu Hệ Thống

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (v10.0+)
- [SQL Server](https://www.microsoft.com/en-us/sql-server/sql-server-downloads) (Express hoặc Developer Edition)
- Git

### 1. Clone Repository

```bash
git clone https://github.com/LetIvanCook/SmartMacro-Engine.git
cd SmartMacro-Engine
```

### 2. Cấu Hình Biến Môi Trường (`.env`) & `dotnet user-secrets`

Tuyệt đối **không commit** mật khẩu, khóa JWT thật hoặc API key vào Git.

#### a) Môi trường Local Development (`.NET User Secrets` & `appsettings.Development.json`)
1. Tạo file cấu hình local từ file mẫu (file này đã được `.gitignore` bỏ qua):
   ```powershell
   Copy-Item SmartMacro.Api/appsettings.Development.example.json SmartMacro.Api/appsettings.Development.json
   ```
2. Lưu các khóa nhạy cảm bằng `dotnet user-secrets` (hoặc biến môi trường):
   ```powershell
   dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=.\SQLEXPRESS;Database=SmartMacroEngine;Trusted_Connection=True;TrustServerCertificate=True;" --project SmartMacro.Api
   dotnet user-secrets set "Jwt:Key" "<your-jwt-secret-at-least-32-chars>" --project SmartMacro.Api
   dotnet user-secrets set "Anthropic:ApiKey" "<your-anthropic-api-key>" --project SmartMacro.Api
   dotnet user-secrets set "Anthropic:Model" "claude-sonnet-5-5" --project SmartMacro.Api
   ```
   > **Lưu ý về tên model Anthropic:** Giá trị gợi ý `claude-sonnet-5-5` trong các file cấu hình mẫu cần được xác nhận lại trên tài liệu chính thức của Anthropic (Models overview) trước khi gọi API thật.

#### b) Môi trường Docker Compose (`.env`)
Khi chạy bằng `docker compose`, copy `.env.example` thành `.env` và điền các biến bắt buộc (`docker-compose.yml` dùng `${VAR:?message}` nên sẽ báo lỗi rõ ràng nếu thiếu `SA_PASSWORD` hoặc `JWT_SECRET`):
```powershell
Copy-Item .env.example .env
# Sửa SA_PASSWORD, JWT_SECRET, ANTHROPIC_API_KEY, ANTHROPIC_MODEL trong file .env
docker compose up --build -d
```

> **Lưu ý:** Dự án sử dụng **Code-First Approach** với EF Core Migrations. Chạy lệnh `dotnet tool run dotnet-ef database update --project SmartMacro.Api --startup-project SmartMacro.Api` để tạo database tự động từ migrations. Không cần script SQL bổ sung.

### 3. Restore & Chạy Ứng Dụng

```bash
# Restore NuGet packages
dotnet restore

# Chạy API (profile http mặc định: http://localhost:5000; profile https: https://localhost:7034)
dotnet run --project SmartMacro.Api
```

Sau khi chạy, truy cập **Swagger UI** tại: `https://localhost:<port>/swagger`

### 4. Chạy Unit Tests

```bash
# Chạy toàn bộ test suite
dotnet test

# Chạy test kèm code coverage report
dotnet test --collect:"XPlat Code Coverage" --results-directory ./TestResults
```

---

## 📡 API Surface

### Public Endpoints (Không yêu cầu Token)

| Method | Endpoint | Mô Tả |
|---|---|---|
| `POST` | `/api/auth/register` | Đăng ký tài khoản mới. Body: `{ email, password, fullName, ... }` |
| `POST` | `/api/auth/login` | Đăng nhập & nhận JWT Token. Body: `{ email, password }` |

### Protected Endpoints (Yêu cầu Header: `Authorization: Bearer <token>`)

| Method | Endpoint | Mô Tả |
|---|---|---|
| `GET` | `/api/dashboard/{userId}/dashboard` | 🔒 Lấy toàn bộ dữ liệu Dashboard: thông tin User, mục tiêu Macro hôm nay, kho thực phẩm, và **kết quả thuật toán tối ưu khẩu phần ăn** |
| `GET` | `/api/users/{id}` | 🔒 Lấy thông tin chi tiết một User |
| `PUT` | `/api/users/{id}` | 🔒 Cập nhật thông tin User (partial update) |
| `DELETE` | `/api/users/{id}` | 🔒 Xóa tài khoản User |

### Ví Dụ Response — Dashboard

```json
{
  "user": {
    "userId": 1,
    "fullName": "Nguyen Van A",
    "goalType": "cutting"
  },
  "dailyTarget": {
    "targetKcal": 2200.00,
    "targetProteinG": 180.00,
    "targetCarbsG": 220.00,
    "targetFatG": 65.00
  },
  "inventory": [
    {
      "foodName": "Chicken Breast",
      "quantityGrams": 500.00,
      "proteinGPer100g": 31.00,
      "carbsGPer100g": 0.00,
      "fatGPer100g": 3.60
    }
  ],
  "optimizationResult": {
    "isSuccessful": true,
    "allocations": [
      { "foodName": "Chicken Breast", "allocatedGrams": 350.25 },
      { "foodName": "Brown Rice", "allocatedGrams": 280.00 }
    ]
  }
}
```

---

## 🧪 Testing Strategy

Dự án áp dụng **Structured Testing Methodology** cho các thuật toán cốt lõi:

| Test File | Target | Phương Pháp | Thư Viện |
|---|---|---|---|
| `AuthServiceTests.cs` | AuthService | Moq + In-Memory Config | xUnit, Moq |
| `DashboardServiceTests.cs` | DashboardService | EF Core InMemoryDatabase + AutoMapper | xUnit, FluentAssertions |
| `MacroOptimizationEngineTests.cs` | MacroOptimizationEngine | Equivalence Partitioning & Boundary Value Analysis | xUnit |

### CI/CD Pipeline

Mỗi Pull Request vào `main` hoặc `develop` tự động kích hoạt pipeline (kèm job `Frontend` và `Lint PR Title`):

```
Restore → Build (Release) → Run Tests + Coverlet Coverage → Upload Results → PR Summary Report
```

---

## 🧠 Tại Sao Dự Án Này?

SmartMacro Engine được phát triển nhằm giải quyết bài toán thực tế trong fitness: **làm thế nào để tận dụng tối đa nguyên liệu trong tủ lạnh mà vẫn đạt chính xác mục tiêu dinh dưỡng?** Dự án là showcase cho:

- Ứng dụng **Operations Research** (Quy hoạch tuyến tính) vào bài toán thực tế
- Thiết kế **Clean Architecture** với Dependency Injection trong .NET
- Xây dựng **RESTful API** có xác thực JWT hoàn chỉnh
- Áp dụng **Software Testing** có phương pháp luận (EP/BVA) cho algorithmic code

---

## 📄 License

This project is licensed under the MIT License.

## Branching Strategy

Dự án áp dụng quy trình GitFlow đơn giản hóa:

| Branch | Mục đích |
|--------|----------|
| `main` | Production-ready code, tự động build & push Docker image lên GHCR |
| `develop` | Nhánh tích hợp chính (working branch) |
| `feature/*` | Nhánh phát triển từng tính năng riêng biệt (rẽ nhánh từ `develop`) |

**Workflow**:
1. Tạo nhánh `feature/ten-tinh-nang` từ `develop`.
2. Phát triển & kiểm thử local (`dotnet test`).
3. Tạo Pull Request vào `develop` -> CI build & test tự động.
4. Merge vào `develop` -> chuẩn bị release.
5. Tạo Pull Request từ `develop` vào `main` -> CI build, test & tự động đóng gói Docker image push lên GHCR (`ghcr.io/letivancook/smartmacro-engine`).

---

## 🛠️ Local Setup — Playwright & AI Research

Khi kích hoạt tính năng **AI Competitor Research** ở môi trường Local/Development, cần cài đặt browser Chromium cho Playwright:

```powershell
pwsh SmartMacro.Api/bin/Debug/net10.0/playwright.ps1 install chromium
# Hoặc trên PowerShell 5.1 (Windows PowerShell):
powershell -File SmartMacro.Api/bin/Debug/net10.0/playwright.ps1 install chromium
```

> **Lưu ý:**
> - Tính năng này mặc định **TẮT** ở môi trường Production (`Research:Enabled = false`) và được bật ở `appsettings.Development.json`.
> - API Key Anthropic được cấu hình an toàn bằng User Secrets (không commit vào source code):
>   ```powershell
>   cd SmartMacro.Api
>   dotnet user-secrets set "Anthropic:ApiKey" "<your-api-key>"
>   ```

