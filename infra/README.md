# ContractHub — Terraform (Tuần 10: module, remote state, Terragrunt)

Từ Tuần 10 hạ tầng được chia thành module dùng chung và các root riêng cho từng môi trường, mỗi root có state riêng trong S3. Quyết định và lý do đầy đủ: [ADR-010](../docs/adr/ADR-010-terraform-module-and-remote-state.md). Thư mục phẳng cũ [terraform/](terraform/) (Tuần 7-9) vẫn còn để đối chiếu, không dùng để deploy nữa.

## Cấu trúc thư mục

```
infra/
├── bootstrap/        tạo bucket S3 lưu state, chạy một lần, state của chính nó để local
├── modules/          code dùng chung (foundation, alb, api-service, edge), không có backend và provider
└── envs/
    ├── staging/      foundation/  alb/  api-service/  edge/
    └── production/   foundation/  alb/  api-service/  edge/
```

Mỗi thư mục trong `envs/<môi trường>/<module>/` là một root độc lập gồm hai file: `main.tf` (backend S3, provider, lời gọi module, đọc output của root đứng trước bằng `terraform_remote_state`) và `terragrunt.hcl` (khai báo thứ tự phụ thuộc). State nằm trong bucket tại key `<môi trường>/<module>/terraform.tfstate`.

Phụ thuộc giữa các root (mũi tên là "phải apply trước"):

```
foundation → alb → api-service
foundation → api-service
alb → edge
```

## Chuẩn bị một lần

1. Bucket lưu state. Chỉ chạy một lần cho cả account; bucket nằm ngoài stack nên không bị destroy cùng stack.

```powershell
cd infra/bootstrap
terraform init
terraform apply
```

2. Cache provider dùng chung. Mỗi thư mục `.terraform` chứa binary provider AWS nặng khoảng 686 MB và Terragrunt chạy `init` trong thư mục cache của nó, nên nếu không có cache thì một root mất khoảng 2 phút chỉ để tải provider. Đặt biến môi trường vĩnh viễn:

```powershell
[Environment]::SetEnvironmentVariable('TF_PLUGIN_CACHE_DIR', "$env:USERPROFILE\.terraform.d\plugin-cache", 'User')
New-Item -ItemType Directory -Force "$env:USERPROFILE\.terraform.d\plugin-cache"
```

Mở terminal mới để biến có hiệu lực. Với cache, một root chạy `plan` mất khoảng 15 giây.

3. Terragrunt (`winget install Gruntwork.Terragrunt`). Mỗi `terragrunt.hcl` đặt `terraform_binary = "terraform"` vì Terragrunt mặc định tìm OpenTofu.

## Lệnh hằng ngày

Chạy trong `infra/envs/<môi trường>/`. Terragrunt tự sắp thứ tự theo `dependencies`.

```powershell
cd infra/envs/staging
terragrunt run --all plan        # luôn đọc plan trước, nhất là production
terragrunt run --all apply       # apply đúng thứ tự: foundation, alb, api-service, edge
terragrunt run --all destroy     # tự đi ngược thứ tự: edge, api-service, alb, foundation
```

Với `apply` và `destroy`, Terragrunt hỏi xác nhận từng lần; không thêm `--non-interactive` khi chạy production trừ khi đã đọc plan.

## Làm việc với một root lẻ

Khi chỉ sửa một module (ví dụ security group của ECS task), chạy trong đúng root đó:

```powershell
cd infra/envs/staging/api-service
terragrunt run -- plan
terragrunt run -- apply
```

Chạy thẳng `terraform` trong thư mục root cũng được, vì `main.tf` vẫn hợp lệ (backend nằm trong file này):

```powershell
terraform init
terraform plan
```

Nếu root phụ thuộc root khác thì root đứng trước phải có state (đã apply), vì `terraform_remote_state` đọc output từ state đó. Plan một root mà root đứng trước chưa apply sẽ báo lỗi thiếu output.

## Thứ tự apply và destroy

Apply: `foundation`, rồi `alb`, rồi `api-service`; `edge` chạy sau `alb`. Destroy đi ngược lại, `foundation` cuối cùng vì các root khác dùng VPC của nó. Bucket state không bị destroy.

Chạy cả hai môi trường cùng lúc nhân đôi các thành phần tính phí theo giờ (NAT Gateway, ALB, và CloudFront, WAF): khoảng 0,08 đến 0,10 USD mỗi giờ cho mỗi môi trường. Destroy ngay sau khi verify xong.

ECR của môi trường mới tạo chưa có image, nên task ECS báo `CannotPullContainerError` và ALB trả 503 cho tới khi build và push image. Cách build và push xem [terraform/README.md](terraform/README.md), thay `ecr_repository_url` bằng `terragrunt output` trong `envs/<môi trường>/api-service`.

## Phát hiện drift

Chạy tay trong từng môi trường (exit code 2 nghĩa là có drift trong ít nhất một root):

```powershell
cd infra/envs/staging
terragrunt run --all plan -- -detailed-exitcode
```

Chưa có job CI chạy tự động theo lịch: CI/CD là Tuần 14 và cần một IAM role cho pipeline assume qua OIDC (xem ADR-010 mục Operational Impact), chưa tồn tại ở tuần này. Cho tới khi có, phải tự chạy lệnh trên định kỳ; `terraform plan` không tự chạy.

## Khoá state

Backend dùng `use_lockfile = true`: một lần `apply` đang chạy giữ một object khoá cạnh file state trong S3, lần `apply` thứ hai lên cùng root sẽ bị chặn với `Error acquiring the state lock` (HTTP 412). Nếu một lần apply bị ngắt giữa chừng và khoá còn kẹt, dùng `terraform force-unlock <ID>` với ID trong thông báo lỗi, và chỉ khi chắc chắn không còn tiến trình nào đang chạy.
