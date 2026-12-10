variable "project_name" {
  description = "Name prefix for every resource, includes the environment (e.g. contracthub-staging) so two environments never collide in one account."
  type        = string
}

variable "vpc_id" {
  type = string
}

variable "private_subnet_ids" {
  description = "Subnets for the DB subnet group. RDS requires at least two AZs even for a single-AZ instance."
  type        = list(string)
}

variable "engine_version" {
  description = "Postgres major version. Keep it equal to the postgres image in docker-compose.yml so local and AWS behave the same."
  type        = string
  default     = "16"
}

variable "instance_class" {
  description = "Lab scale."
  type        = string
  default     = "db.t4g.micro"
}

variable "allocated_storage" {
  description = "GiB."
  type        = number
  default     = 20
}

variable "tags" {
  description = "Common tags applied to every resource in this module."
  type        = map(string)
  default     = {}
}
