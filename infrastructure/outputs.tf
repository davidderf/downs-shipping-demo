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
