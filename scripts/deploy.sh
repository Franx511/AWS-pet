#!/usr/bin/env bash
# Deploy one image to one environment: run migrations, roll the ECS service, check /health/ready.
# Usage: scripts/deploy.sh <staging|production> <image-uri>
# Needs AWS credentials for that environment's CI role, plus aws CLI, jq and curl.
# Resource names follow project_name = contracthub-<env> in infra/envs.
set -euo pipefail

env="$1"
image="$2"
prefix="contracthub-${env}"
cluster="${prefix}-cluster"
service="${prefix}-api"

# Register a copy of the latest revision of a family with only the image changed, so every
# other setting (roles, secrets, env vars) still comes from Terraform. Prints the new ARN.
register() {
  aws ecs describe-task-definition --task-definition "$1" --query taskDefinition --output json \
    | jq --arg img "$image" '.containerDefinitions[0].image = $img
        | {family, taskRoleArn, executionRoleArn, networkMode, containerDefinitions,
           requiresCompatibilities, cpu, memory}
        | with_entries(select(.value != null))' > "${RUNNER_TEMP:-/tmp}/taskdef.json"
  aws ecs register-task-definition --cli-input-json "file://${RUNNER_TEMP:-/tmp}/taskdef.json" \
    --query taskDefinition.taskDefinitionArn --output text
}

echo "::group::Migrate ${env}"
network=$(aws ecs describe-services --cluster "$cluster" --services "$service" \
  --query 'services[0].networkConfiguration' --output json)
migrate_td=$(register "${prefix}-db-migrate")
task=$(aws ecs run-task --cluster "$cluster" --launch-type FARGATE \
  --task-definition "$migrate_td" --network-configuration "$network" \
  --query 'tasks[0].taskArn' --output text)
aws ecs wait tasks-stopped --cluster "$cluster" --tasks "$task"
exit_code=$(aws ecs describe-tasks --cluster "$cluster" --tasks "$task" \
  --query 'tasks[0].containers[0].exitCode' --output text)
if [ "$exit_code" != "0" ]; then
  echo "Migration failed (exit code ${exit_code}). Logs: CloudWatch group /ecs/${service}, stream prefix db-migrate."
  exit 1
fi
echo "::endgroup::"

echo "::group::Deploy ${env}"
api_td=$(register "$service")
aws ecs update-service --cluster "$cluster" --service "$service" --task-definition "$api_td" > /dev/null
# Waits until the new task is healthy behind the ALB and the old one has drained.
aws ecs wait services-stable --cluster "$cluster" --services "$service"
echo "::endgroup::"

echo "::group::Health check ${env}"
dns=$(aws elbv2 describe-load-balancers --names "${prefix}-api" \
  --query 'LoadBalancers[0].DNSName' --output text)
curl --fail --silent --show-error --retry 5 --retry-delay 10 --retry-all-errors "http://${dns}/health/ready"
echo
echo "::endgroup::"
