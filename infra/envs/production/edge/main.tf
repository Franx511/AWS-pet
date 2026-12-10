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
    key          = "production/edge/terraform.tfstate"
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

# CloudFront requires its WAF web ACL in us-east-1 regardless of the distribution being global.
provider "aws" {
  alias   = "us_east_1"
  region  = "us-east-1"
  profile = "Phong-A56"

  default_tags {
    tags = {
      managed-by  = "terraform"
      Project     = "ContractHub"
      Environment = local.environment
    }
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

module "edge" {
  source = "../../../modules/edge"

  providers = {
    aws           = aws
    aws.us_east_1 = aws.us_east_1
  }

  project_name = local.project_name
  alb_dns_name = data.terraform_remote_state.alb.outputs.alb_dns_name
}

output "cloudfront_domain_name" {
  value = module.edge.cloudfront_domain_name
}
