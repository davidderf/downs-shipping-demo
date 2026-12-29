output "operations_api_name" {
  description = "The Operations API's App Service name."
  value       = azurerm_linux_web_app.operations_api.name
}

output "operations_api_url" {
  description = "The Operations API's address, with no trailing slash."
  value       = local.operations_api_url
}

output "operations_web_name" {
  description = "The Operations web's Container App name."
  value       = azurerm_container_app.operations_web.name
}

output "operations_web_url" {
  description = "The Operations web's address, with no trailing slash."
  value       = local.operations_web_url
}

output "database_server" {
  description = "The SQL server's full address."
  value       = azurerm_mssql_server.downs.fully_qualified_domain_name
}

output "database_name" {
  description = "The database's name."
  value       = azapi_resource.database.name
}

output "api_identity_name" {
  description = "The name of the identity that the Operations API uses to reach other Azure resources."
  value       = azurerm_user_assigned_identity.operations_api.name
}

output "api_identity_client_id" {
  description = "The client ID of the Operations API's identity."
  value       = azurerm_user_assigned_identity.operations_api.client_id
  sensitive   = true
}
