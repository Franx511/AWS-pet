output "ecr_repository_url" {
  description = "Push ContractHub.Api images here before the ECS service can start a healthy task."
  value       = aws_ecr_repository.api.repository_url
}

output "ecs_cluster_name" {
  value = aws_ecs_cluster.this.name
}

output "ecs_service_name" {
  value = aws_ecs_service.api.name
}

output "db_bootstrap_task_family" {
  description = "Run once with `aws ecs run-task` after the data root is applied, see the comment in main.tf."
  value       = aws_ecs_task_definition.db_bootstrap.family
}

output "api_sg_id" {
  value = aws_security_group.api.id
}
