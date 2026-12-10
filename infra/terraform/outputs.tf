output "ecr_repository_url" {
  description = "Push ContractHub.Api images here before applying/updating the ECS service."
  value       = aws_ecr_repository.api.repository_url
}

output "alb_dns_name" {
  description = "Public DNS name of the ALB — curl this (not localhost) to reach ContractHub.Api on AWS."
  value       = aws_lb.api.dns_name
}

output "ecs_cluster_name" {
  value = aws_ecs_cluster.this.name
}

output "ecs_service_name" {
  value = aws_ecs_service.api.name
}

output "vpc_id" {
  value = aws_vpc.main.id
}

output "public_subnet_ids" {
  value = aws_subnet.public[*].id
}

output "private_subnet_ids" {
  description = "ECS tasks live here. Verify Must-have: no public IP, unreachable directly from the internet."
  value       = aws_subnet.private[*].id
}

output "nat_gateway_public_ip" {
  value = aws_eip.nat.public_ip
}

output "cloudfront_domain_name" {
  description = "Public entry point — curl this, not the ALB DNS name, to go through CloudFront + WAF."
  value       = aws_cloudfront_distribution.api.domain_name
}

output "api_gateway_endpoint" {
  description = "Week 9 Hands-on #2: same /health/live via API Gateway + VPC Link, for latency/cost comparison against alb_dns_name directly."
  value       = "${trimsuffix(aws_apigatewayv2_stage.default.invoke_url, "/")}/health/live"
}
