terraform_binary = "terraform"

# Copy the whole infra/ tree into the cache so ../../../modules in main.tf still resolves.
terraform {
  source = "../../..//envs/production/data"

  exclude_from_copy = ["**/.terraform", "**/.terragrunt-cache"]
}

dependencies {
  paths = ["../foundation"]
}
