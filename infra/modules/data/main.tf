# Week 13: RDS pulled forward from Week 16 so the database password can be owned by
# Secrets Manager (manage_master_user_password) instead of living in code or in state.
# ElastiCache stays out until Week 23, ConnectionStrings__Cache is still a placeholder.

resource "aws_security_group" "db" {
  name        = "${var.project_name}-db"
  description = "ContractHub Postgres"
  vpc_id      = var.vpc_id

  # No rules here on purpose. The ingress rule from the API tasks is created in the
  # api-service root, because the API security group lives there (a rule in this
  # module would make data and api-service depend on each other).
  tags = var.tags
}

resource "aws_db_subnet_group" "this" {
  name       = "${var.project_name}-db"
  subnet_ids = var.private_subnet_ids
  tags       = var.tags
}

resource "aws_db_instance" "this" {
  identifier = "${var.project_name}-db"

  engine         = "postgres"
  engine_version = var.engine_version
  instance_class = var.instance_class

  allocated_storage = var.allocated_storage
  storage_type      = "gp3"
  storage_encrypted = true

  db_name  = "contracthub"
  username = "contracthub"

  # RDS generates the password, stores it in Secrets Manager and can rotate it. The
  # value never passes through Terraform, so it is not in the state file.
  manage_master_user_password = true

  db_subnet_group_name   = aws_db_subnet_group.this.name
  vpc_security_group_ids = [aws_security_group.db.id]
  publicly_accessible    = false
  multi_az               = false

  backup_retention_period = 1

  # shortcut: lab settings, the instance can be destroyed without a final snapshot.
  # Production data needs deletion_protection = true and skip_final_snapshot = false.
  skip_final_snapshot = true
  deletion_protection = false

  tags = var.tags
}

# Application login. The master user above only grants rights and runs migrations, the
# API connects as contracthub_app (SELECT/INSERT/UPDATE/DELETE, no DDL). The role itself is
# created by the db-bootstrap task in modules/api-service, because the database sits in a
# private subnet that Terraform on a laptop cannot reach.
#
# The password is generated as an ephemeral value and written with a write-only argument,
# so it never reaches the Terraform state or plan. Changing it means bumping
# secret_string_wo_version and re-running the bootstrap task.
ephemeral "aws_secretsmanager_random_password" "app" {
  password_length     = 32
  exclude_punctuation = true
}

resource "aws_secretsmanager_secret" "app" {
  name = "${var.project_name}-db-app"

  # shortcut: lab setting, lets destroy/apply cycles reuse the name immediately. Keep the
  # default recovery window (7-30 days) for anything that is not disposable.
  recovery_window_in_days = 0

  tags = var.tags
}

resource "aws_secretsmanager_secret_version" "app" {
  secret_id = aws_secretsmanager_secret.app.id
  secret_string_wo = jsonencode({
    username = "contracthub_app"
    password = ephemeral.aws_secretsmanager_random_password.app.random_password
  })
  secret_string_wo_version = 1
}
