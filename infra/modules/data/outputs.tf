output "db_address" {
  value = aws_db_instance.this.address
}

output "db_port" {
  value = aws_db_instance.this.port
}

output "db_name" {
  value = aws_db_instance.this.db_name
}

output "db_secret_arn" {
  description = "Secret created by RDS. JSON with username and password only, no host."
  value       = aws_db_instance.this.master_user_secret[0].secret_arn
}

output "db_sg_id" {
  value = aws_security_group.db.id
}

output "db_app_secret_arn" {
  description = "Secret for the contracthub_app login. JSON with username and password."
  value       = aws_secretsmanager_secret.app.arn
}
