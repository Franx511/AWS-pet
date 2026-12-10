variable "project_name" {
  description = "Name prefix for every resource, includes the environment (e.g. contracthub-staging) so two environments never collide in one account."
  type        = string
}

variable "alb_dns_name" {
  description = "ALB DNS name used as the CloudFront origin."
  type        = string
}

variable "tags" {
  description = "Common tags applied to every resource in this module."
  type        = map(string)
  default     = {}
}
