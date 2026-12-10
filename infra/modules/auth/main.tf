# Week 13: authentication for ContractHub.Api (ADR-011). Cognito proves who the caller is and
# which tenants they belong to; the API decides what they may do.

data "aws_region" "current" {}

resource "aws_cognito_user_pool" "this" {
  name = "${var.project_name}-users"

  username_attributes      = ["email"]
  auto_verified_attributes = ["email"]

  # Admin-created users only. A SaaS onboarding flow decides who gets an account, not a public
  # sign-up form.
  admin_create_user_config {
    allow_admin_create_user_only = true
  }

  password_policy {
    minimum_length    = 12
    require_lowercase = true
    require_uppercase = true
    require_numbers   = true
    require_symbols   = false
  }

  # shortcut: no MFA and no deletion protection, lab settings. Production needs
  # mfa_configuration = "ON" (or OPTIONAL) and deletion_protection = "ACTIVE".
  mfa_configuration   = "OFF"
  deletion_protection = "INACTIVE"

  tags = var.tags
}

# Tenant membership is a Cognito group, not a custom attribute. Custom attributes are not
# copied into the access token (only the ID token), and the API validates access tokens.
# Groups appear in the access token as the `cognito:groups` claim and only an admin can change
# them, so a user cannot grant themselves another tenant. A user in several tenants is simply
# in several groups.
resource "aws_cognito_user_group" "tenant" {
  for_each     = toset(var.tenant_ids)
  name         = "tenant-${each.value}"
  user_pool_id = aws_cognito_user_pool.this.id
  description  = "Members of tenant ${each.value}"
}

resource "aws_cognito_user_pool_client" "api" {
  name         = "${var.project_name}-api"
  user_pool_id = aws_cognito_user_pool.this.id

  generate_secret = false

  # Admin-initiated password auth lets a test sign in from the CLI with IAM credentials
  # (`aws cognito-idp admin-initiate-auth`), without exposing a password flow to the internet.
  # shortcut: a real frontend would use the authorization code flow with PKCE instead.
  explicit_auth_flows = [
    "ALLOW_ADMIN_USER_PASSWORD_AUTH",
    "ALLOW_REFRESH_TOKEN_AUTH",
  ]

  access_token_validity  = var.access_token_minutes
  id_token_validity      = var.access_token_minutes
  refresh_token_validity = 7

  token_validity_units {
    access_token  = "minutes"
    id_token      = "minutes"
    refresh_token = "days"
  }

  enable_token_revocation       = true
  prevent_user_existence_errors = "ENABLED"
}
