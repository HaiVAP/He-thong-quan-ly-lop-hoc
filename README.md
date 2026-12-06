# EduHub — Hệ thống Quản lý Lớp học & Nộp bài Trực tuyến

**EduHub** là nền tảng quản lý lớp học trực tuyến xây dựng trên **ASP.NET Core 8 Web API**, **React + TypeScript (Vite)**, **PostgreSQL 16** và **MinIO (S3-compatible Object Storage)** theo kiến trúc **Modular Monolith**.

---

## 1. Cấu trúc Solution (`backend/EduHub.sln`)

```text
backend/
├── EduHub.sln
├── Dockerfile                         # Multi-stage: restore -> test -> publish -> final
├── EduHub.Api/                        # Host API, Swagger, Healthcheck, Storage (MinIO S3)
├── src/
│   ├── EduHub.Shared/                 # BaseEntity, ApiResponse, AppExceptions, GlobalExceptionMiddleware, InMemoryEventBus
│   ├── EduHub.Contracts/              # Cross-module contracts (IUserDirectory, IClassAccess, IStorageService, IModuleStatistics, Domain Events)
│   └── Modules/
│       ├── EduHub.Identity/           # Schema: identity (Users, Auth, JWT)
│       ├── EduHub.Academics/          # Schema: academics (Departments, ClassRooms, ClassMembers)
│       ├── EduHub.Assignments/        # Schema: assignments (Assignments, Submissions, Grading)
│       ├── EduHub.Communication/      # Schema: communication (Announcements & Event Handlers)
│       ├── EduHub.Materials/          # Schema: materials (MaterialCategories, Materials)
│       └── EduHub.Statistics/         # Tổng hợp thống kê toàn hệ thống qua IModuleStatistics
└── tests/
    ├── EduHub.UnitTests/              # xUnit + InMemoryDatabase + Moq (Services, EventBus, Storage, Middleware)
    ├── EduHub.ArchTests/              # NetArchTest.Rules (ràng buộc cô lập module & controller)
    └── EduHub.Tests/                  # Bộ kiểm thử tích hợp đơn vị & kiến trúc bổ sung
```

---

## 2. Yêu cầu môi trường & Cách chạy từ máy sạch

Chỉ cần **Docker** và **Docker Compose** (không bắt buộc cài .NET SDK hay Node.js trên máy):

```bash
# 1. Tạo file biến môi trường từ mẫu
cp .env.example .env

# 2. Build và khởi động toàn bộ hệ thống (PostgreSQL, MinIO, Backend API, Frontend)
docker compose up -d --build
```

Để dừng hệ thống mà vẫn giữ dữ liệu DB & file MinIO:
```bash
docker compose down
```

### Cloudflare Tunnel cho `edulms.id.vn`

Thêm domain vào Cloudflare và hoàn tất nameserver activation trước khi làm tiếp. Tạo một Tunnel trong Cloudflare Zero Trust, rồi thêm các Public Hostname sau:

| Hostname | Service |
| :--- | :--- |
| `edulms.id.vn` | `http://frontend:80` |
| `api.edulms.id.vn` | `http://api:8080` |
| `storage.edulms.id.vn` | `http://minio:9000` |

Dán Tunnel token vào `CLOUDFLARE_TUNNEL_TOKEN` trong `.env` (không chia sẻ hoặc commit token). Đảm bảo các URL trong `.env` là `https://edulms.id.vn`, `https://api.edulms.id.vn` và `https://storage.edulms.id.vn`, rồi chạy từ thư mục gốc:

```bash
docker compose --profile tunnel up -d --build
```

Chỉ public MinIO S3 API qua `storage` hostname, không public MinIO Console (`9001`) hoặc PostgreSQL. Máy Mac, Docker Desktop và kết nối Internet phải luôn hoạt động để domain truy cập được.

---

## 3. Các cổng dịch vụ

| Dịch vụ | URL / Cổng | Ghi chú |
| :--- | :--- | :--- |
| **Frontend (React + Nginx)** | `http://localhost:5173` | Giao diện người dùng |
| **Backend API (.NET 8)** | `http://localhost:8080` | Healthcheck: `GET /health` |
| **Swagger UI** | `http://localhost:8080/swagger` | Tài liệu API tương tác (hỗ trợ JWT Bearer) |
| **MinIO S3 API** | `http://localhost:9000` | Endpoint nhận Presigned Upload/Download |
| **MinIO Console** | `http://localhost:9001` | Giao diện quản trị bucket (`eduhub-bucket`) |
| **PostgreSQL 16** | `5432` (nội bộ `eduhub-net`) | Không publish ra host để đảm bảo an toàn |
| **Jenkins CI/CD** *(tùy chọn)* | `http://localhost:8081` | Chạy bằng `docker compose -f docker-compose.jenkins.yml up -d --build` |

---

## 4. Tài khoản quản trị ban đầu

Không tạo tài khoản hoặc dữ liệu demo. Khi database identity trống, API tạo một quản trị viên nếu `BOOTSTRAP_ADMIN_NAME`, `BOOTSTRAP_ADMIN_EMAIL` và `BOOTSTRAP_ADMIN_PASSWORD` đã được cấu hình trong `.env`. Mật khẩu được lưu dưới dạng hash; tài khoản chỉ được tạo một lần.

Tài khoản MinIO Console dùng `MINIO_ROOT_USER` và `MINIO_ROOT_PASSWORD` trong `.env`.

---

## 5. Cách chạy Kiểm thử (Tests)

### Chạy toàn bộ Unit Tests & Architecture Tests qua Docker (khuyến nghị)
```bash
docker build --target test ./backend
```

### Chạy trực tiếp bằng .NET 8 SDK (nếu máy đã cài .NET 8)
```bash
dotnet test backend/EduHub.sln
```

### Kiểm thử API thủ công
- Mở file [docs/eduhub-api.http](docs/eduhub-api.http) bằng **REST Client** (VS Code) hoặc JetBrains HTTP Client để chạy thử toàn bộ luồng nghiệp vụ từ đăng nhập, tạo lớp, nộp bài, chấm điểm đến upload/download MinIO.

---

## 6. CI/CD với Jenkins & GitHub Actions

- **GitHub Actions** ([.github/workflows/ci.yml](.github/workflows/ci.yml)): tự động build .NET 8, chạy `dotnet test`, build React TypeScript và kiểm tra `docker compose config` trên mỗi PR / push vào `main` và `develop`.
- **Jenkins** ([Jenkinsfile](Jenkinsfile) & [docker-compose.jenkins.yml](docker-compose.jenkins.yml)):
  ```bash
  docker compose -f docker-compose.jenkins.yml up -d --build
  ```
  Pipeline gồm 5 stage: `Checkout` ➔ `Test` (`docker build --target test ./backend`) ➔ `Build Images` ➔ `Deploy` (chỉ chạy trên nhánh `main`) ➔ `Health Check` (`/health`).
