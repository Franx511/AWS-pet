terraform_binary = "terraform" # Terragrunt defaults to OpenTofu

# Copy the whole infra/ tree into the cache so ../../../modules in main.tf still resolves.
terraform {
  source = "../../..//envs/staging/foundation"

  exclude_from_copy = ["**/.terraform", "**/.terragrunt-cache"]
}
