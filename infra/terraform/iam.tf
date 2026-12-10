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

# Task role: what the running application itself can call via the AWS SDK.
# ContractHub.Api doesn't call any AWS service yet (Secrets Manager/Cognito land in
# Week 13) — empty policy on purpose. Least privilege means granting nothing until
# there's a real, demonstrated need, not pre-granting for hypothetical future calls.
resource "aws_iam_role" "task" {
  name               = "${var.project_name}-api-task"
  assume_role_policy = data.aws_iam_policy_document.ecs_task_assume.json
  tags               = var.tags
}
