# Week 9 Hands-on #2: ALB-only vs API Gateway + VPC Link, same endpoint, for a
# latency/cost comparison. API Gateway is "Supporting" depth (AWS Service Depth
# Policy) — one endpoint only, HTTP API (cheaper/simpler than REST API) with a
# VPC Link private integration straight to the existing ALB listener (HTTP API
# VPC Links can target an ALB listener directly, unlike REST API VPC Links
# which require an NLB — avoids provisioning extra infra for this experiment).

resource "aws_security_group" "apigw_vpc_link" {
  name        = "${var.project_name}-apigw-vpc-link"
  description = "ENIs for the API Gateway VPC Link reaching the ALB"
  vpc_id      = aws_vpc.main.id

  egress {
    from_port   = 0
    to_port     = 0
    protocol    = "-1"
    cidr_blocks = ["0.0.0.0/0"]
  }

  tags = var.tags
}

resource "aws_apigatewayv2_vpc_link" "api" {
  name               = "${var.project_name}-vpc-link"
  security_group_ids = [aws_security_group.apigw_vpc_link.id]
  subnet_ids         = aws_subnet.private[*].id

  tags = var.tags
}

resource "aws_apigatewayv2_api" "api" {
  name          = "${var.project_name}-http-api"
  protocol_type = "HTTP"

  tags = var.tags
}

resource "aws_apigatewayv2_integration" "alb" {
  api_id             = aws_apigatewayv2_api.api.id
  integration_type   = "HTTP_PROXY"
  integration_method = "ANY"
  integration_uri    = aws_lb_listener.http.arn
  connection_type    = "VPC_LINK"
  connection_id      = aws_apigatewayv2_vpc_link.api.id
}

resource "aws_apigatewayv2_route" "health" {
  api_id    = aws_apigatewayv2_api.api.id
  route_key = "GET /health/live"
  target    = "integrations/${aws_apigatewayv2_integration.alb.id}"
}

resource "aws_apigatewayv2_stage" "default" {
  api_id      = aws_apigatewayv2_api.api.id
  name        = "$default"
  auto_deploy = true

  tags = var.tags
}
