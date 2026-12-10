variable "aws_region" {
  description = "AWS region to deploy the ContractHub compute stack into."
  type        = string
  default     = "ap-southeast-2"
}

variable "aws_profile" {
  description = <<-EOT
    AWS CLI profile Terraform authenticates as. Hardcoded as a default here (not left
    to an ambient $env:AWS_PROFILE) after a real account mix-up in Week 7: the stack
    got created under the wrong profile because the shell's active profile wasn't
    what the person running `terraform apply` assumed it was.
  EOT
  type        = string
  default     = "Phong-A56"
}

variable "project_name" {
  description = "Name prefix for every resource in this stack."
  type        = string
  default     = "contracthub"
}

variable "vpc_cidr" {
  description = "CIDR block for the ContractHub VPC."
  type        = string
  default     = "10.0.0.0/16"
}

variable "public_subnet_cidrs" {
  description = "Public subnet CIDRs, one per AZ. ALB and the NAT Gateway live here."
  type        = list(string)
  default     = ["10.0.0.0/24", "10.0.1.0/24"]
}

variable "private_subnet_cidrs" {
  description = "Private subnet CIDRs, one per AZ. ECS tasks live here — no public IP."
  type        = list(string)
  default     = ["10.0.10.0/24", "10.0.11.0/24"]
}

variable "container_port" {
  description = "Port ContractHub.Api listens on inside the container (matches ASPNETCORE_URLS and the Dockerfile)."
  type        = number
  default     = 8080
}

variable "container_image_tag" {
  description = "Image tag to deploy. Must already exist in the ECR repo this stack creates — build and `docker push` it before the ECS service can start a healthy task (see README.md)."
  type        = string
  default     = "latest"
}

variable "task_cpu" {
  description = "Fargate task vCPU units (256 = 0.25 vCPU) — lab scale, not sized for real traffic."
  type        = string
  default     = "256"
}

variable "task_memory" {
  description = "Fargate task memory in MiB — must be a valid (cpu, memory) pair for Fargate."
  type        = string
  default     = "512"
}

variable "desired_count" {
  description = "Number of ECS tasks to run. Single task for Week 7 compute wiring — multi-AZ HA is Week 16."
  type        = number
  default     = 1
}

variable "health_check_path" {
  description = <<-EOT
    Path the ALB target group polls. Defaults to /health/live, not /health/ready:
    Week 7-9 run with no Postgres/Valkey stood up in AWS yet (see ADR-007), so
    /health/ready would report Unhealthy forever and the ALB would never have a
    healthy target. Revisit once Week 8+ wires real dependencies into this VPC.
  EOT
  type        = string
  default     = "/health/live"
}

variable "tags" {
  description = "Common tags applied to every resource in this stack."
  type        = map(string)
  default = {
    Project   = "ContractHub"
    ManagedBy = "Terraform"
    Week      = "08-networking"
  }
}
