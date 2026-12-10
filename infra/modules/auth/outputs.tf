output "user_pool_id" {
  value = aws_cognito_user_pool.this.id
}

output "client_id" {
  value = aws_cognito_user_pool_client.api.id
}

output "issuer" {
  description = "Value of the `iss` claim and the base for the JWKS URL. Goes into Authentication__Authority."
  value       = "https://cognito-idp.${data.aws_region.current.name}.amazonaws.com/${aws_cognito_user_pool.this.id}"
}
