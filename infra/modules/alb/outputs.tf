output "alb_sg_id" {
  description = "api-service allows ingress from this security group only."
  value       = aws_security_group.alb.id
}

output "target_group_arn" {
  value = aws_lb_target_group.api.arn
}

output "alb_dns_name" {
  description = "Public DNS name of the ALB, the CloudFront origin."
  value       = aws_lb.api.dns_name
}
