variable "resource_group_name" {
  description = "The existing resource group that holds everything. Terraform never creates, changes or deletes it."
  type        = string
}

variable "budget_alert_email" {
  description = "Who gets an email when the month's spending reaches the budget."
  type        = string
  sensitive   = true
}
