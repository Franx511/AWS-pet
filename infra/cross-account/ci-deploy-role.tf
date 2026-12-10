# Tuần 14 (CI/CD): OIDC provider và hai role CI cho GitHub Actions.
#
# Quyết định (Tuần 14): staging và production hiện cùng chạy trong một account (098170462565), nên file này
# chỉ áp dụng MỘT lần cho account đó. Một account chỉ có một OIDC provider cho mỗi URL, vì vậy provider
# được tạo một lần và dùng chung cho hai role: `ci-deploy-staging` và `ci-deploy-production`. Khi ContractHub
# tách production sang account riêng (ADR-010b), áp dụng lại file này ở account mới và bỏ role không cần.
#
# Pipeline (GitHub Actions) không giữ access key dài hạn. Nó trình OIDC token cho role bên dưới,
# role chỉ tin token của đúng repo và đúng GitHub Environment.
#
# Hệ quả cần biết: vì cùng một account, ranh giới giữa hai role chỉ là điều kiện `sub` của trust policy
# cộng với permission policy. Khi `power_user_first_run = true`, role staging về mặt quyền vẫn chạm được
# tài nguyên production. Khi `false`, mỗi role chỉ được gọi lên tài nguyên có tiền tố `contracthub-<env>-`.
#
# Áp dụng (chạy tay, bằng profile quản trị, không qua pipeline):
#   terraform -chdir=infra/cross-account init
#   terraform -chdir=infra/cross-account apply
#   terraform -chdir=infra/cross-account output ci_deploy_role_arns

terraform {
  required_version = ">= 1.10"

  required_providers {
    aws = {
      source  = "hashicorp/aws"
      version = "~> 5.0"
    }
  }

  backend "s3" {
    bucket       = "contracthub-tfstate-098170462565"
    key          = "shared/ci-deploy/terraform.tfstate"
    region       = "ap-southeast-2"
    profile      = "Phong-A56"
    encrypt      = true
    use_lockfile = true
  }
}

provider "aws" {
  region  = "ap-southeast-2"
  profile = "Phong-A56" # hardcoded on purpose, see infra/terraform/variables.tf (Week 7 account mix-up)

  default_tags {
    tags = {
      managed-by = "terraform"
      Project    = "ContractHub"
    }
  }
}

variable "github_repo" {
  description = "owner/repo đúng như trong claim `sub`. Repo dùng subject claim bất biến nên có kèm ID: owner@ownerId/repo@repoId (xem GET /repos/{owner}/{repo}/actions/oidc/customization/sub). Tạo lại repo thì repoId đổi."
  type        = string
  default     = "Franx511@87139279/AWS-pet@1490814493"
}

variable "power_user_first_run" {
  description = "true: hai role dùng PowerUserAccess, chỉ để chạy thí nghiệm Câu D lần đầu. false: quyền tối thiểu theo môi trường. Đổi sang false ngay sau thí nghiệm."
  type        = bool
  default     = false
}

data "aws_caller_identity" "current" {}
data "aws_region" "current" {}

locals {
  account = data.aws_caller_identity.current.account_id
  region  = data.aws_region.current.name

  # Mỗi role chỉ tin một dạng claim `sub`. Cả hai môi trường đều dùng GitHub Environment, vì job chỉ đọc được
  # biến của Environment (AWS_ROLE_ARN) khi khai báo `environment:`, và khai báo đó đổi claim `sub` sang dạng environment.
  # staging:    Environment `staging`, không có required reviewer (deploy tự động khi merge vào main).
  # production: Environment `production`, có required reviewer.
  # Nhánh được phép phải giới hạn ở phía GitHub: bật "Deployment branches" của hai Environment chỉ cho `main`,
  # vì claim dạng environment không chứa tên nhánh.
  allowed_sub = {
    staging    = "repo:${var.github_repo}:environment:staging"
    production = "repo:${var.github_repo}:environment:production"
  }
}

resource "aws_iam_openid_connect_provider" "github" {
  url            = "https://token.actions.githubusercontent.com"
  client_id_list = ["sts.amazonaws.com"]
  # AWS kiểm chứng chứng chỉ của GitHub bằng thư viện root CA tin cậy của chính AWS và bỏ qua giá trị này,
  # nhưng API vẫn nhận một thumbprint nên để nguyên giá trị của GitHub.
  thumbprint_list = ["6938fd4d98bab03faadb97b34396831e3780aea1"]
}

data "aws_iam_policy_document" "trust" {
  for_each = local.allowed_sub

  statement {
    actions = ["sts:AssumeRoleWithWebIdentity"]

    principals {
      type        = "Federated"
      identifiers = [aws_iam_openid_connect_provider.github.arn]
    }

    condition {
      test     = "StringEquals"
      variable = "token.actions.githubusercontent.com:aud"
      values   = ["sts.amazonaws.com"]
    }

    condition {
      test     = "StringEquals"
      variable = "token.actions.githubusercontent.com:sub"
      values   = [each.value]
    }
  }
}

resource "aws_iam_role" "ci_deploy" {
  for_each = local.allowed_sub

  name                 = "ci-deploy-${each.key}"
  assume_role_policy   = data.aws_iam_policy_document.trust[each.key].json
  max_session_duration = 3600
}

# Chỉ dùng cho lần chạy đầu (thí nghiệm Câu D). PowerUserAccess loại các action iam:*, nên Terraform tạo
# aws_iam_role qua role này được dự đoán là bị từ chối.
resource "aws_iam_role_policy_attachment" "power_user" {
  for_each = var.power_user_first_run ? aws_iam_role.ci_deploy : {}

  role       = each.value.name
  policy_arn = "arn:aws:iam::aws:policy/PowerUserAccess"
}

# Quyền tối thiểu cho pipeline ứng dụng (scripts/deploy.sh): push image, chạy task migrate, đổi revision
# của service, đọc DNS của ALB. Pipeline không chạy Terraform và không đụng security group hay bucket state,
# nên không cấp quyền nào cho hai thứ đó; thay đổi hạ tầng vẫn apply tay.
data "aws_iam_policy_document" "deploy" {
  for_each = local.allowed_sub

  statement {
    sid       = "EcrLogin"
    actions   = ["ecr:GetAuthorizationToken"]
    resources = ["*"] # action này không giới hạn theo tài nguyên được
  }

  statement {
    sid = "EcrPushOwnRepo"
    actions = [
      "ecr:BatchCheckLayerAvailability", "ecr:BatchGetImage", "ecr:CompleteLayerUpload",
      "ecr:DescribeImages", "ecr:GetDownloadUrlForLayer", "ecr:InitiateLayerUpload",
      "ecr:PutImage", "ecr:UploadLayerPart",
    ]
    resources = ["arn:aws:ecr:${local.region}:${local.account}:repository/contracthub-${each.key}-api"]
  }

  # Production không build lại: nó kéo đúng image đã test ở staging rồi đẩy sang repo của mình.
  dynamic "statement" {
    for_each = each.key == "production" ? [1] : []
    content {
      sid       = "EcrPullStagingImage"
      actions   = ["ecr:BatchCheckLayerAvailability", "ecr:BatchGetImage", "ecr:GetDownloadUrlForLayer"]
      resources = ["arn:aws:ecr:${local.region}:${local.account}:repository/contracthub-staging-api"]
    }
  }

  statement {
    sid = "EcsReadAndRegister"
    # Ba action này không giới hạn theo tài nguyên được; register chỉ tạo revision mới, không chạy gì.
    actions   = ["ecs:DescribeTaskDefinition", "ecs:RegisterTaskDefinition", "elasticloadbalancing:DescribeLoadBalancers"]
    resources = ["*"]
  }

  statement {
    sid       = "EcsRollOwnService"
    actions   = ["ecs:DescribeServices", "ecs:UpdateService"]
    resources = ["arn:aws:ecs:${local.region}:${local.account}:service/contracthub-${each.key}-cluster/contracthub-${each.key}-api"]
  }

  statement {
    sid       = "EcsRunMigrateTask"
    actions   = ["ecs:RunTask"]
    resources = ["arn:aws:ecs:${local.region}:${local.account}:task-definition/contracthub-${each.key}-db-migrate:*"]

    condition {
      test     = "ArnEquals"
      variable = "ecs:cluster"
      values   = ["arn:aws:ecs:${local.region}:${local.account}:cluster/contracthub-${each.key}-cluster"]
    }
  }

  statement {
    sid       = "EcsWatchTasks"
    actions   = ["ecs:DescribeTasks"]
    resources = ["arn:aws:ecs:${local.region}:${local.account}:task/contracthub-${each.key}-cluster/*"]
  }

  # Task definition gắn execution role và task role, nên ai đăng ký hay chạy nó phải được "trao" hai role đó.
  # Giới hạn đúng hai role của môi trường mình và chỉ trao cho ECS, để không gắn được role khác vào task.
  statement {
    sid     = "PassOwnTaskRoles"
    actions = ["iam:PassRole"]
    resources = [
      "arn:aws:iam::${local.account}:role/contracthub-${each.key}-api-execution",
      "arn:aws:iam::${local.account}:role/contracthub-${each.key}-api-task",
    ]

    condition {
      test     = "StringEquals"
      variable = "iam:PassedToService"
      values   = ["ecs-tasks.amazonaws.com"]
    }
  }
}

resource "aws_iam_role_policy" "deploy" {
  for_each = var.power_user_first_run ? {} : aws_iam_role.ci_deploy

  name   = "deploy-${each.key}"
  role   = each.value.name
  policy = data.aws_iam_policy_document.deploy[each.key].json
}

# ARN không phải bí mật. Đặt từng giá trị vào biến AWS_ROLE_ARN của GitHub Environment tương ứng.
output "ci_deploy_role_arns" {
  value = { for env, role in aws_iam_role.ci_deploy : env => role.arn }
}
