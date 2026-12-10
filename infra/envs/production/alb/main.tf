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
    key          = "production/alb/terraform.tfstate"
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

module "alb" {
  source = "../../../modules/alb"

  project_name      = local.project_name
  vpc_id            = data.terraform_remote_state.foundation.outputs.vpc_id
  public_subnet_ids = data.terraform_remote_state.foundation.outputs.public_subnet_ids
}

output "alb_sg_id" {
  value = module.alb.alb_sg_id
}

output "target_group_arn" {
  value = module.alb.target_group_arn
}

output "alb_dns_name" {
  value = module.alb.alb_dns_name
}
