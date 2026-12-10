variable "project_name" {
  description = "Name prefix for every resource, includes the environment (e.g. contracthub-staging) so two environments never collide in one account."
  type        = string
}

variable "vpc_cidr" {
  description = "CIDR block for the VPC."
  type        = string
}

variable "public_subnet_cidrs" {
  description = "Public subnet CIDRs, one per AZ. ALB and the NAT Gateway live here."
  type        = list(string)
}

variable "private_subnet_cidrs" {
  description = "Private subnet CIDRs, one per AZ. ECS tasks live here, no public IP."
  type        = list(string)
}

variable "tags" {
  description = "Common tags applied to every resource in this module."
  type        = map(string)
  default     = {}
}
