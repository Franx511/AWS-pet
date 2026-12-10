resource "aws_ecs_cluster" "this" {
  name = "${var.project_name}-cluster"
  tags = var.tags
}

resource "aws_security_group" "api" {
  name        = "${var.project_name}-api"
  description = "ContractHub.Api ECS Fargate tasks"
  vpc_id      = aws_vpc.main.id

  ingress {
    description     = "From the ALB only"
    from_port       = var.container_port
    to_port         = var.container_port
    protocol        = "tcp"
    security_groups = [aws_security_group.alb.id]
  }

  egress {
    # No RDS/ElastiCache security group exists yet (that's Week 16/23), so there's
    # nothing to scope egress to — traffic still leaves wide open, just through the
    # NAT Gateway now instead of a public IP. Narrow this once a real data-layer SG
    # exists to target (see ADR-008 Reversal Conditions).
    from_port   = 0
    to_port     = 0
    protocol    = "-1"
    cidr_blocks = ["0.0.0.0/0"]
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

        # Placeholder connection strings: Program.cs throws at startup if these config
        # keys are missing at all, but nothing actually opens these connections until
        # /health/ready or a Contracts/Orders request is hit — neither happens in the
        # Week 7 compute-only wiring test. Replace with real RDS/ElastiCache endpoints
        # once Week 8+ stands up the VPC/data layer these depend on.
        { name = "ConnectionStrings__ContractHub", value = "Host=placeholder;Port=5432;Database=contracthub;Username=contracthub;Password=placeholder" },
        { name = "ConnectionStrings__Cache", value = "placeholder:6379" }
      ]

      logConfiguration = {
        logDriver = "awslogs"
        options = {
          "awslogs-group"         = aws_cloudwatch_log_group.api.name
          "awslogs-region"        = var.aws_region
          "awslogs-stream-prefix" = "api"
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
    subnets          = aws_subnet.private[*].id
    security_groups  = [aws_security_group.api.id]
    assign_public_ip = false # private subnet now — outbound goes through the NAT Gateway
  }

  load_balancer {
    target_group_arn = aws_lb_target_group.api.arn
    container_name   = "contracthub-api"
    container_port   = var.container_port
  }

  depends_on = [aws_lb_listener.http]

  tags = var.tags
}
