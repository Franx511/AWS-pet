output "cloudfront_domain_name" {
  description = "Public entry point, curl this (not the ALB DNS name) to go through CloudFront + WAF."
  value       = aws_cloudfront_distribution.api.domain_name
}
