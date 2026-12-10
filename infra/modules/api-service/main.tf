resource "aws_ecs_cluster" "this" {
  name = "${var.project_name}-cluster"
  tags = var.tags
}

resource "aws_security_group" "api" {
  name        = "${var.project_name}-api"
  description = "ContractHub.Api ECS Fargate tasks"
  vpc_id      = var.vpc_id

  ingress {
    description     = "From the ALB only"
    from_port       = var.container_port
    to_port         = var.container_port
    protocol        = "tcp"
    security_groups = [var.alb_sg_id]
  }

  egress {
    description = "HTTPS to AWS APIs through the NAT Gateway (ECR, CloudWatch Logs, Secrets Manager)"
    from_port   = 443
    to_port     = 443
    protocol    = "tcp"
    # shortcut: a security group cannot filter by domain, so any host on 443 is reachable.
    # Upgrade to VPC endpoints (no NAT, no 0.0.0.0/0) when there is real data to protect,
    # see ADR-008 Reversal Conditions. DNS to the VPC resolver is not filtered by security groups.
    cidr_blocks = ["0.0.0.0/0"]
  }

  egress {
    description     = "Postgres, database security group only"
    from_port       = var.db_port
    to_port         = var.db_port
    protocol        = "tcp"
    security_groups = [var.db_sg_id]
  }

  tags = var.tags
}

resource "aws_ecs_task_definition" "api" {
  family                   = "${var.project_name}-api"
  requires_compatibilities = ["FARGATE"]
  network_mode             = "awsvpc"
  cpu                      = var.task_cpu
  memory                   = var.task_memory
  execution_role_arn       = aws_iam_role.execution.arn
  task_role_arn            = aws_iam_role.task.arn

  container_definitions = jsonencode([
    {
      name      = "contracthub-api"
      image     = "${aws_ecr_repository.api.repository_url}:${var.container_image_tag}"
      essential = true

      portMappings = [{
        containerPort = var.container_port
        protocol      = "tcp"
      }]

      environment = [
        { name = "ASPNETCORE_ENVIRONMENT", value = "Production" },
        { name = "ASPNETCORE_URLS", value = "http://+:${var.container_port}" },

        # Week 7-9 have no Postgres/Valkey in AWS yet (ADR-007). AutoMigrateOnStartup
        # must be false here or the app crashes on boot trying to migrate a database
        # that doesn't exist (see docs/notebook/week7-anw.md for the real repro).
        { name = "ContractHub__AutoMigrateOnStartup", value = "false" },

        # Week 13: Postgres is real. Program.cs builds the connection string from these
        # parts when ConnectionStrings:ContractHub is absent; username and password come
        # from Secrets Manager below, never from this file.
        { name = "Database__Host", value = var.db_address },
        { name = "Database__Port", value = tostring(var.db_port) },
        { name = "Database__Name", value = var.db_name },

        { name = "Authentication__Authority", value = var.auth_issuer },
        { name = "Authentication__ClientId", value = var.auth_client_id },

        # Empty on purpose: no cache exists yet (ElastiCache lands in Week 23), and an
        # empty value overrides the localhost address in appsettings.json so Program.cs
        # skips the cache readiness check instead of probing a host that is not there.
        { name = "ConnectionStrings__Cache", value = "" }
      ]

      # ECS reads the secret with the execution role when the task starts and injects it
      # as env vars. The `:key::` suffix picks one field of the secret's JSON.
      secrets = [
        { name = "Database__Username", valueFrom = "${var.db_app_secret_arn}:username::" },
        { name = "Database__Password", valueFrom = "${var.db_app_secret_arn}:password::" }
      ]

      logConfiguration = {
        logDriver = "awslogs"
        options = {
          "awslogs-group"         = aws_cloudwatch_log_group.api.name
          "awslogs-region"        = data.aws_region.current.name
          "awslogs-stream-prefix" = "api"
        }
      }
    }
  ])

  tags = var.tags
}

# One-off task, not a service: creates the contracthub_app login and grants it DML only.
# Run it once after `data` is applied (and again after changing the app password):
#   aws ecs run-task --cluster <cluster> --launch-type FARGATE --task-definition <family>-db-bootstrap \
#     --network-configuration "awsvpcConfiguration={subnets=[<private>],securityGroups=[<api sg>]}"
# It runs inside the VPC because the database has no route from outside. Idempotent.
resource "aws_ecs_task_definition" "db_bootstrap" {
  family                   = "${var.project_name}-db-bootstrap"
  requires_compatibilities = ["FARGATE"]
  network_mode             = "awsvpc"
  cpu                      = "256"
  memory                   = "512"
  execution_role_arn       = aws_iam_role.execution.arn

  container_definitions = jsonencode([
    {
      name      = "db-bootstrap"
      image     = "postgres:${var.db_engine_major}-alpine"
      essential = true

      command = ["sh", "-c", <<-EOT
        set -eu
        psql "host=$DB_HOST port=$DB_PORT dbname=$DB_NAME sslmode=require" \
          -v ON_ERROR_STOP=1 -v apppw="$APP_PASSWORD" -v appuser="$APP_USER" <<'SQL'
        SELECT format('CREATE ROLE %I LOGIN PASSWORD %L', :'appuser', :'apppw')
          WHERE NOT EXISTS (SELECT FROM pg_roles WHERE rolname = :'appuser') \gexec
        SELECT format('ALTER ROLE %I PASSWORD %L', :'appuser', :'apppw') \gexec
        SELECT format('GRANT CONNECT ON DATABASE %I TO %I', current_database(), :'appuser') \gexec
        SELECT format('GRANT USAGE ON SCHEMA public TO %I', :'appuser') \gexec
        SELECT format('GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO %I', :'appuser') \gexec
        SELECT format('GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA public TO %I', :'appuser') \gexec
        SELECT format('ALTER DEFAULT PRIVILEGES FOR ROLE %I IN SCHEMA public GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO %I', current_user, :'appuser') \gexec
        SELECT format('ALTER DEFAULT PRIVILEGES FOR ROLE %I IN SCHEMA public GRANT USAGE, SELECT ON SEQUENCES TO %I', current_user, :'appuser') \gexec
        SQL
      EOT
      ]

      environment = [
        { name = "DB_HOST", value = var.db_address },
        { name = "DB_PORT", value = tostring(var.db_port) },
        { name = "DB_NAME", value = var.db_name }
      ]

      secrets = [
        { name = "PGUSER", valueFrom = "${var.db_secret_arn}:username::" },
        { name = "PGPASSWORD", valueFrom = "${var.db_secret_arn}:password::" },
        { name = "APP_USER", valueFrom = "${var.db_app_secret_arn}:username::" },
        { name = "APP_PASSWORD", valueFrom = "${var.db_app_secret_arn}:password::" }
      ]

      logConfiguration = {
        logDriver = "awslogs"
        options = {
          "awslogs-group"         = aws_cloudwatch_log_group.api.name
          "awslogs-region"        = data.aws_region.current.name
          "awslogs-stream-prefix" = "db-bootstrap"
        }
      }
    }
  ])

  tags = var.tags
}

# Week 14: one-off task the pipeline runs before rolling the service. It starts the API
# image with --migrate-only and the owner (master) login, because contracthub_app only has
# DML and cannot create tables. Tables it creates get DML for contracthub_app through the
# default privileges set by db-bootstrap. The pipeline registers a copy of this definition
# with the commit-SHA image on every deploy; the tag below is only the initial value.
resource "aws_ecs_task_definition" "db_migrate" {
  family                   = "${var.project_name}-db-migrate"
  requires_compatibilities = ["FARGATE"]
  network_mode             = "awsvpc"
  cpu                      = "256"
  memory                   = "512"
  execution_role_arn       = aws_iam_role.execution.arn

  container_definitions = jsonencode([
    {
      name      = "db-migrate"
      image     = "${aws_ecr_repository.api.repository_url}:${var.container_image_tag}"
      essential = true
      command   = ["--migrate-only"]

      environment = [
        { name = "ContractHub__AutoMigrateOnStartup", value = "false" },
        { name = "Database__Host", value = var.db_address },
        { name = "Database__Port", value = tostring(var.db_port) },
        { name = "Database__Name", value = var.db_name },
        { name = "ConnectionStrings__Cache", value = "" }
      ]

      secrets = [
        { name = "Database__Username", valueFrom = "${var.db_secret_arn}:username::" },
        { name = "Database__Password", valueFrom = "${var.db_secret_arn}:password::" }
      ]

      logConfiguration = {
        logDriver = "awslogs"
        options = {
          "awslogs-group"         = aws_cloudwatch_log_group.api.name
          "awslogs-region"        = data.aws_region.current.name
          "awslogs-stream-prefix" = "db-migrate"
        }
      }
    }
  ])

  tags = var.tags
}

resource "aws_ecs_service" "api" {
  name            = "${var.project_name}-api"
  cluster         = aws_ecs_cluster.this.id
  task_definition = aws_ecs_task_definition.api.arn
  desired_count   = var.desired_count
  launch_type     = "FARGATE"

  network_configuration {
    subnets          = var.private_subnet_ids
    security_groups  = [aws_security_group.api.id]
    assign_public_ip = false # private subnet now — outbound goes through the NAT Gateway
  }

  load_balancer {
    target_group_arn = var.target_group_arn
    container_name   = "contracthub-api"
    container_port   = var.container_port
  }

  # Week 14: the pipeline owns which revision runs (it registers a copy of this task
  # definition with the commit-SHA image). Without this, the next terraform apply would
  # roll the service back to the revision Terraform created.
  lifecycle {
    ignore_changes = [task_definition]
  }

  tags = var.tags
}

# Execution role: what ECS itself needs to pull the image from ECR and ship logs to
# CloudWatch — not application permissions.
data "aws_iam_policy_document" "ecs_task_assume" {
  statement {
    actions = ["sts:AssumeRole"]

    principals {
      type        = "Service"
      identifiers = ["ecs-tasks.amazonaws.com"]
    }
  }
}

resource "aws_iam_role" "execution" {
  name               = "${var.project_name}-api-execution"
  assume_role_policy = data.aws_iam_policy_document.ecs_task_assume.json
  tags               = var.tags
}

resource "aws_iam_role_policy_attachment" "execution_managed" {
  role       = aws_iam_role.execution.name
  policy_arn = "arn:aws:iam::aws:policy/service-role/AmazonECSTaskExecutionRolePolicy"
}

# Read exactly two secrets: the application login (API task) and the master login (only the
# db-bootstrap task uses it). No kms:Decrypt: both use the default aws/secretsmanager key.
# shortcut: the execution role is shared, so the API task definition could also reference the
# master secret. Split into a separate role for the bootstrap task if that matters.
data "aws_iam_policy_document" "execution_read_db_secret" {
  statement {
    actions   = ["secretsmanager:GetSecretValue"]
    resources = [var.db_app_secret_arn, var.db_secret_arn]
  }
}

resource "aws_iam_role_policy" "execution_read_db_secret" {
  name   = "read-db-secret"
  role   = aws_iam_role.execution.id
  policy = data.aws_iam_policy_document.execution_read_db_secret.json
}

resource "aws_vpc_security_group_ingress_rule" "db_from_api" {
  security_group_id            = var.db_sg_id
  referenced_security_group_id = aws_security_group.api.id
  from_port                    = var.db_port
  to_port                      = var.db_port
  ip_protocol                  = "tcp"
  description                  = "Postgres from ContractHub.Api tasks"
}

# Task role: what the running application itself can call via the AWS SDK.
# ContractHub.Api doesn't call any AWS service yet (Secrets Manager/Cognito land in
# Week 13) — empty policy on purpose. Least privilege means granting nothing until
# there's a real, demonstrated need, not pre-granting for hypothetical future calls.
resource "aws_iam_role" "task" {
  name               = "${var.project_name}-api-task"
  assume_role_policy = data.aws_iam_policy_document.ecs_task_assume.json
  tags               = var.tags
}

resource "aws_ecr_repository" "api" {
  name = "${var.project_name}-api"
  # Week 14: tags are commit SHAs and must never be rewritten, so a tag always names the
  # exact image that was tested. A re-run that pushes the same tag fails instead of overwriting.
  image_tag_mutability = "IMMUTABLE"

  # Lab repo re-created/destroyed often across Week 7-9 iterations — without this,
  # `terraform destroy` refuses to delete a repo that still has a pushed image
  # (RepositoryNotEmptyException). A long-lived production repo would want this
  # false to require a deliberate image cleanup before the repo itself can go away.
  force_delete = true

  image_scanning_configuration {
    scan_on_push = true
  }

  tags = var.tags
}

resource "aws_ecr_lifecycle_policy" "api" {
  repository = aws_ecr_repository.api.name

  policy = jsonencode({
    rules = [{
      rulePriority = 1
      description  = "Keep the last 10 images, expire the rest"
      selection = {
        tagStatus   = "any"
        countType   = "imageCountMoreThan"
        countNumber = 10
      }
      action = {
        type = "expire"
      }
    }]
  })
}

resource "aws_cloudwatch_log_group" "api" {
  name              = "/ecs/${var.project_name}-api"
  retention_in_days = 14
  tags              = var.tags
}

data "aws_region" "current" {}
