terraform_binary = "terraform" # Terragrunt defaults to OpenTofu

# No terraform.source block: this root references no shared modules, so Terragrunt runs it
# in place. The S3 backend and the Phong-A56 profile are declared in ci-deploy-role.tf.
