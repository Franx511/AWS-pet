terraform {
  required_version = ">= 1.10"

  required_providers {
    aws = {
      source  = "hashicorp/aws"
      version = "~> 5.0"
    }
  }

  # Backend blocks cannot use variables, so bucket/profile are literal. use_lockfile puts a
  # lock object next to the state in S3 (no DynamoDB table needed, ADR-010).
  backend "s3" {
    bucket       = "contracthub-tfstate-098170462565"
    key          = "production/auth/terraform.tfstate"
    region       = "ap-southeast-2"
    profile      = "Phong-A56"
    encrypt      = true
    use_lockfile = true
  }
}

locals {
  environment  = "production"
  project_name = "contracthub-production"
}

provider "aws" {
  region  = "ap-southeast-2"
  profile = "Phong-A56" # hardcoded on purpose, see infra/terraform/variables.tf (Week 7 account mix-up)

  default_tags {
    tags = {
      managed-by  = "terraform"
      Project     = "ContractHub"
      Environment = local.environment
    }
  }
}

module "auth" {
  source = "../../../modules/auth"

  project_name = local.project_name
}

output "issuer" {
  value = module.auth.issuer
}

output "client_id" {
  value = module.auth.client_id
}

output "user_pool_id" {
  value = module.auth.user_pool_id
}
