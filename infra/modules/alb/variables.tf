variable "project_name" {
  description = "Name prefix for every resource, includes the environment (e.g. contracthub-staging) so two environments never collide in one account."
  type        = string
}

variable "vpc_id" {
  type = string
}

variable "public_subnet_ids" {
  type = list(string)
}

variable "container_port" {
  description = "Port the target group forwards to (matches ASPNETCORE_URLS and the Dockerfile)."
  type        = number
  default     = 8080
}

variable "health_check_path" {
  description = "Path the ALB target group polls. /health/live, not /health/ready: no Postgres/Valkey in AWS yet (ADR-007)."
  type        = string
  default     = "/health/live"
}

variable "tags" {
  description = "Common tags applied to every resource in this module."
  type        = map(string)
  default     = {}
}
