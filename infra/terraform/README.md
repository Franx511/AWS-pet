# ContractHub — Week 7 compute stack (ECS Fargate + ALB + ECR)

Ad-hoc, single root module — đúng scope Tuần 7 (chỉ compute). Tuần 10 sẽ refactor thành `compute/`/`network/`/`edge/` module riêng. Quyết định/lý do đầy đủ: [ADR-007](../../docs/adr/ADR-007-compute-platform.md).

## AWS profile

`provider "aws"` trong [versions.tf](versions.tf) giờ set `profile = var.aws_profile` (default `"Phong-A56"`, khai báo ở [variables.tf](variables.tf)) — **hardcode trong config**, không còn phụ thuộc `$env:AWS_PROFILE` của session. Lý do: Tuần 7 từng bị mix-up account thật (stack tạo nhầm ở account `phongdang` vì lúc đó không set env var, rồi `docker push` lại chạy với `--profile Phong-A56` của 1 account khác → 403) — hardcode default vào chính file Terraform để quyết định "stack này thuộc profile nào" không còn phụ thuộc vào terminal session đang set gì.

Lệnh `aws` CLI thuần (không qua Terraform — `docker login`, `ecs update-service`, `ecs list-tasks`, `logs tail` ở dưới) **không đọc `var.aws_profile`** — chúng tự rơi về profile `[default]` (`~/.aws/config`) nếu thiếu `--profile`, **im lặng, không báo lỗi cấu hình gì cả**, chỉ báo "not found" vì nó hỏi đúng cách nhưng nhầm account (đã bị đúng lỗi này 1 lần — xem [week7-anw.md](../../docs/notebook/week7-anw.md)). Vì vậy mọi lệnh `aws` CLI dưới đây đều ghi rõ `--profile Phong-A56 --region ap-southeast-2` tại chỗ, không dựa vào `$env:AWS_PROFILE` của session (dễ quên set lại ở terminal/session mới).

## Thứ tự deploy

`aws_ecs_service` không set `wait_for_steady_state` — `terraform apply` tạo xong hết (ECR + ALB + ECS cluster/service) ngay cả khi image chưa có trong ECR, không cần `-target` tách riêng. Task đầu tiên sẽ fail pull image (ECS tự retry), tới khi bạn push image thật thì service tự ổn định.

```powershell
# 1. Tạo toàn bộ stack (ECR sẽ có ngay, ECS task ban đầu sẽ fail pull image — bình thường)
terraform init
terraform apply

# 2. Build + push image ContractHub.Api (chạy từ project/be, không phải infra/terraform)
cd ../..
$ecrUrl = (terraform -chdir=infra/terraform output -raw ecr_repository_url)
$registryHost = $ecrUrl.Split('/')[0]  # docker login cần hostname registry, không kèm path repo (/contracthub-api)
# PowerShell 5.1 làm hỏng text khi pipe trực tiếp sang native process (`aws ... | docker login --password-stdin`
# báo 400 Bad Request dù token đúng) — route qua cmd /c để tránh PowerShell pipeline marshalling, không lộ
# password ra argument/history như dùng --password trực tiếp.
cmd /c "aws ecr get-login-password --region ap-southeast-2 --profile Phong-A56 | docker login --username AWS --password-stdin $registryHost"
docker build -t "${ecrUrl}:latest" .
docker push "${ecrUrl}:latest"
cd infra/terraform

# 3. Image đã có — ép ECS deploy lại ngay thay vì chờ retry tự nhiên
aws ecs update-service --cluster contracthub-cluster --service contracthub-api --force-new-deployment --region ap-southeast-2 --profile Phong-A56
```

## Verify (AWS thật, không phải localhost)

```powershell
$alb = terraform output -raw alb_dns_name
curl "http://$alb/health/live"   # kỳ vọng: Healthy, 200
curl "http://$alb/health/ready"  # kỳ vọng: Unhealthy, 503 — ĐÚNG, chưa có Postgres/Valkey thật ở tuần này (xem ADR-007 Trade-offs)
```

Xem ECS task chạy thật, log thật:

```powershell
aws ecs list-tasks --cluster $(terraform output -raw ecs_cluster_name) --region ap-southeast-2 --profile Phong-A56
aws logs tail /ecs/contracthub-api --follow --region ap-southeast-2 --profile Phong-A56
```

## Verify network segmentation (Week 8) — VPC Reachability Analyzer

Test "connect bằng browser/curl tới private IP từ ngoài internet" **không chứng minh được gì** — private IP không route được từ internet dù security group có mở hay không, timeout xảy ra ở tầng routing, SG chưa bao giờ được evaluate. Muốn chứng minh đúng rule SG (`ingress chỉ từ ALB SG`) đang thật sự chặn, phải phân tích path **từ bên trong VPC** — dùng Reachability Analyzer thay vì tự dựng EC2 instance để test tay.

```powershell
$vpcId = terraform output -raw vpc_id
$taskArn = aws ecs list-tasks --cluster contracthub-cluster --service-name contracthub-api --region ap-southeast-2 --profile Phong-A56 --query 'taskArns[0]' --output text
$taskEni = aws ecs describe-tasks --cluster contracthub-cluster --tasks $taskArn --region ap-southeast-2 --profile Phong-A56 --query "tasks[0].attachments[0].details[?name=='networkInterfaceId'].value" --output text

# Positive control: ALB -> ECS task trên container port 8080 — kỳ vọng Reachable: true
# EC2 filter "description" không match wildcard đáng tin cậy (ALB ENI description dạng
# "ELB app/contracthub-api/<id>") — lấy hết ENI trong VPC rồi lọc client-side bằng contains().
$albEni = aws ec2 describe-network-interfaces --filters "Name=vpc-id,Values=$vpcId" --region ap-southeast-2 --profile Phong-A56 --query "NetworkInterfaces[?contains(Description, 'contracthub-api')].NetworkInterfaceId | [0]" --output text
# Nếu vẫn ra "None": liệt kê hết để tìm đúng Description tay —
# aws ec2 describe-network-interfaces --filters "Name=vpc-id,Values=$vpcId" --region ap-southeast-2 --profile Phong-A56 --query 'NetworkInterfaces[*].{Id:NetworkInterfaceId,Desc:Description}' --output table
$pathOk = aws ec2 create-network-insights-path --source $albEni --destination $taskEni --destination-port 8080 --protocol tcp --region ap-southeast-2 --profile Phong-A56 --query 'NetworkInsightsPath.NetworkInsightsPathId' --output text
$analysisOk = aws ec2 start-network-insights-analysis --network-insights-path-id $pathOk --region ap-southeast-2 --profile Phong-A56 --query 'NetworkInsightsAnalysis.NetworkInsightsAnalysisId' --output text
Start-Sleep -Seconds 20
aws ec2 describe-network-insights-analyses --network-insights-analysis-ids $analysisOk --region ap-southeast-2 --profile Phong-A56 --query 'NetworkInsightsAnalyses[0].{Reachable:NetworkPathFound,Explanations:Explanations}'

# Negative control: traffic từ internet (Internet Gateway) -> thẳng vào task, bỏ qua ALB — kỳ vọng
# Reachable: false, Explanations chỉ thẳng rule security group nào chặn.
# NAT Gateway KHÔNG phải source type hợp lệ cho Reachability Analyzer (chỉ: instance,
# network-interface, internet-gateway, vpn-gateway, vpc-endpoint, vpc-peering-connection,
# transit-gateway...) — dùng Internet Gateway, vừa hợp lệ vừa đúng bài test hơn.
$igwId = aws ec2 describe-internet-gateways --filters "Name=attachment.vpc-id,Values=$vpcId" --region ap-southeast-2 --profile Phong-A56 --query 'InternetGateways[0].InternetGatewayId' --output text
$pathBlocked = aws ec2 create-network-insights-path --source $igwId --destination $taskEni --destination-port 8080 --protocol tcp --region ap-southeast-2 --profile Phong-A56 --query 'NetworkInsightsPath.NetworkInsightsPathId' --output text
$analysisBlocked = aws ec2 start-network-insights-analysis --network-insights-path-id $pathBlocked --region ap-southeast-2 --profile Phong-A56 --query 'NetworkInsightsAnalysis.NetworkInsightsAnalysisId' --output text
Start-Sleep -Seconds 20
aws ec2 describe-network-insights-analyses --network-insights-analysis-ids $analysisBlocked --region ap-southeast-2 --profile Phong-A56 --query 'NetworkInsightsAnalyses[0].{Reachable:NetworkPathFound,Explanations:Explanations}'

# Dọn dẹp — mỗi lần phân tích tính phí (~$0.10), không để path thừa lại.
# Phải xoá analysis trước path (path không xoá được khi còn analysis gắn vào).
aws ec2 delete-network-insights-analysis --network-insights-analysis-id $analysisOk --region ap-southeast-2 --profile Phong-A56
aws ec2 delete-network-insights-analysis --network-insights-analysis-id $analysisBlocked --region ap-southeast-2 --profile Phong-A56
aws ec2 delete-network-insights-path --network-insights-path-id $pathOk --region ap-southeast-2 --profile Phong-A56
aws ec2 delete-network-insights-path --network-insights-path-id $pathBlocked --region ap-southeast-2 --profile Phong-A56
```

2 phân tích này là 2 bằng chứng tách biệt: positive control chứng minh path hợp lệ (ALB→task) thật sự thông; negative control chứng minh nguồn không phải ALB SG bị chặn đúng chỗ (không phải chỉ vì "không có route"). Chỉ có 1 trong 2 không đủ — path "Reachable: false" một mình có thể do route sai chứ không phải do SG, phải có positive control đối chứng mới tách biệt được nguyên nhân.

## Teardown (đừng để ALB chạy lâu không dùng — tốn phí theo giờ)

`terraform destroy` tự dùng đúng `var.aws_profile` (không cần `--profile`, không cần set `$env:AWS_PROFILE`) — vì nó qua Terraform provider, không phải `aws` CLI thuần.

```powershell
terraform destroy
```

## Known limitations tuần này (xem ADR-007 đầy đủ)

- Dùng default VPC (public subnet) — chưa có network segmentation, Tuần 8 sẽ thay.
- ALB health check trỏ `/health/live` chứ không phải `/health/ready` — vì chưa có DB thật.
- Connection string Postgres/Valkey trong task definition là placeholder, không trỏ đâu cả.
