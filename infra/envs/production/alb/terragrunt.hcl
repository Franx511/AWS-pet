terraform_binary = "terraform"

# Copy the whole infra/ tree into the cache so ../../../modules in main.tf still resolves.
terraform {
  source = "../../..//envs/production/alb"

  exclude_from_copy = ["**/.terraform", "**/.terragrunt-cache"]
}

# Orders run --all only. Values still come from terraform_remote_state in main.tf.
dependencies {
  paths = ["../foundation"]
}
