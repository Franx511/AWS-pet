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
    key          = "production/api-service/terraform.tfstate"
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

data "terraform_remote_state" "foundation" {
  backend = "s3"

  config = {
    bucket  = "contracthub-tfstate-098170462565"
    key     = "production/foundation/terraform.tfstate"
    region  = "ap-southeast-2"
    profile = "Phong-A56"
  }
}

data "terraform_remote_state" "alb" {
  backend = "s3"

  config = {
    bucket  = "contracthub-tfstate-098170462565"
    key     = "production/alb/terraform.tfstate"
    region  = "ap-southeast-2"
    profile = "Phong-A56"
  }
}

data "terraform_remote_state" "data" {
  backend = "s3"

  config = {
    bucket  = "contracthub-tfstate-098170462565"
    key     = "production/data/terraform.tfstate"
    region  = "ap-southeast-2"
    profile = "Phong-A56"
  }
}

data "terraform_remote_state" "auth" {
  backend = "s3"

  config = {
    bucket  = "contracthub-tfstate-098170462565"
    key     = "production/auth/terraform.tfstate"
    region  = "ap-southeast-2"
    profile = "Phong-A56"
  }
}

module "api_service" {
  source = "../../../modules/api-service"

  project_name       = local.project_name
  vpc_id             = data.terraform_remote_state.foundation.outputs.vpc_id
  private_subnet_ids = data.terraform_remote_state.foundation.outputs.private_subnet_ids
  alb_sg_id          = data.terraform_remote_state.alb.outputs.alb_sg_id
  target_group_arn   = data.terraform_remote_state.alb.outputs.target_group_arn
  db_address         = data.terraform_remote_state.data.outputs.db_address
  db_port            = data.terraform_remote_state.data.outputs.db_port
  db_name            = data.terraform_remote_state.data.outputs.db_name
  db_secret_arn      = data.terraform_remote_state.data.outputs.db_secret_arn
  db_app_secret_arn  = data.terraform_remote_state.data.outputs.db_app_secret_arn
  db_sg_id           = data.terraform_remote_state.data.outputs.db_sg_id
  auth_issuer        = data.terraform_remote_state.auth.outputs.issuer
  auth_client_id     = data.terraform_remote_state.auth.outputs.client_id
}

output "ecr_repository_url" {
  value = module.api_service.ecr_repository_url
}

output "ecs_cluster_name" {
  value = module.api_service.ecs_cluster_name
}

output "ecs_service_name" {
  value = module.api_service.ecs_service_name
}
