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
    key          = "staging/foundation/terraform.tfstate"
    region       = "ap-southeast-2"
    profile      = "Phong-A56"
    encrypt      = true
    use_lockfile = true
  }
}

locals {
  environment  = "staging"
  project_name = "contracthub-staging"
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

module "foundation" {
  source = "../../../modules/foundation"

  project_name         = local.project_name
  vpc_cidr             = "10.1.0.0/16"
  public_subnet_cidrs  = ["10.1.0.0/24", "10.1.1.0/24"]
  private_subnet_cidrs = ["10.1.10.0/24", "10.1.11.0/24"]
}

output "vpc_id" {
  value = module.foundation.vpc_id
}

output "public_subnet_ids" {
  value = module.foundation.public_subnet_ids
}

output "private_subnet_ids" {
  value = module.foundation.private_subnet_ids
}

output "nat_gateway_public_ip" {
  value = module.foundation.nat_gateway_public_ip
}
