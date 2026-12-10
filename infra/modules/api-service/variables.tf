variable "project_name" {
  description = "Name prefix for every resource, includes the environment (e.g. contracthub-staging) so two environments never collide in one account."
  type        = string
}

variable "vpc_id" {
  type = string
}

variable "private_subnet_ids" {
  type = list(string)
}

variable "alb_sg_id" {
  type = string
}

variable "target_group_arn" {
  type = string
}

variable "db_address" {
  description = "RDS endpoint host, from the data root."
  type        = string
}

variable "db_port" {
  type = number
}

variable "db_name" {
  type = string
}

variable "db_secret_arn" {
  description = "Master secret created by RDS (manage_master_user_password). Only the db-bootstrap task reads it, to create the application login."
  type        = string
}

variable "db_sg_id" {
  description = "Security group of the database. This module adds the ingress rule from the API tasks."
  type        = string
}

variable "container_port" {
  type    = number
  default = 8080
}

variable "container_image_tag" {
  description = "Initial image tag only. From Week 14 the pipeline registers new task definition revisions with the commit-SHA tag, and the service ignores Terraform changes to task_definition."
  type        = string
  default     = "latest"
}

variable "task_cpu" {
  description = "Fargate task vCPU units (256 = 0.25 vCPU), lab scale."
  type        = string
  default     = "256"
}

variable "task_memory" {
  description = "Fargate task memory in MiB, must be a valid (cpu, memory) pair for Fargate."
  type        = string
  default     = "512"
}

variable "desired_count" {
  type    = number
  default = 1
}

variable "tags" {
  description = "Common tags applied to every resource in this module."
  type        = map(string)
  default     = {}
}

variable "db_app_secret_arn" {
  description = "Secret for the contracthub_app login (JSON with username and password). The API task uses this one, never the master secret."
  type        = string
}

variable "db_engine_major" {
  description = "Postgres major version, selects the postgres image the db-bootstrap task runs psql from. Same as the data module's engine_version."
  type        = string
  default     = "16"
}

variable "auth_issuer" {
  description = "Cognito issuer URL, from the auth root. The API validates JWT signature and issuer against it."
  type        = string
}

variable "auth_client_id" {
  description = "Cognito app client id. The API only accepts access tokens issued to this client."
  type        = string
}
