variable "project_name" {
  description = "Name prefix for every resource, includes the environment (e.g. contracthub-staging)."
  type        = string
}

variable "tenant_ids" {
  description = "One Cognito group `tenant-<id>` is created per entry. A user's tenants are the groups they belong to."
  type        = list(string)
  default     = ["demo"]
}

variable "access_token_minutes" {
  description = "Lifetime of the access token the API validates. Short on purpose: the API verifies tokens locally, so a removed user keeps access until this expires."
  type        = number
  default     = 15
}

variable "tags" {
  description = "Common tags applied to every resource in this module."
  type        = map(string)
  default     = {}
}
