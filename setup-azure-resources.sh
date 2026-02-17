#!/bin/bash

# Azure Event Grid Setup Script
# This script creates all required Azure resources for the PoC

set -e  # Exit on error

echo "╔════════════════════════════════════════════════════════╗"
echo "║   Azure Event Grid - Resource Setup Script            ║"
echo "╚════════════════════════════════════════════════════════╝"
echo ""

# Configuration
RESOURCE_GROUP="${RESOURCE_GROUP:-rg-eventgrid-poc}"
LOCATION="${LOCATION:-eastus}"
TOPIC_NAME="${TOPIC_NAME:-topic-eventgrid-poc}"
NAMESPACE_NAME="${NAMESPACE_NAME:-egns-eventgrid-poc}"
NAMESPACE_TOPIC_NAME="${NAMESPACE_TOPIC_NAME:-employees}"
SUBSCRIPTION_NAME="${SUBSCRIPTION_NAME:-employees-sub}"

echo "Configuration:"
echo "  Resource Group: $RESOURCE_GROUP"
echo "  Location: $LOCATION"
echo "  Topic Name: $TOPIC_NAME"
echo "  Namespace Name: $NAMESPACE_NAME"
echo ""

# Check if user is logged in
if ! az account show &> /dev/null; then
    echo "❌ Not logged into Azure. Please run 'az login' first."
    exit 1
fi

SUBSCRIPTION_ID=$(az account show --query id -o tsv)
echo "✓ Using Azure Subscription: $SUBSCRIPTION_ID"
echo ""

# Prompt for setup type
echo "Select setup type:"
echo "  1. Basic (Topic only - for push delivery)"
echo "  2. Full (Topic + Namespace - for push and pull delivery)"
read -p "Enter choice (1 or 2): " SETUP_TYPE

echo ""
echo "Creating resources..."
echo ""

# Create Resource Group
echo "Creating resource group '$RESOURCE_GROUP'..."
az group create \
  --name "$RESOURCE_GROUP" \
  --location "$LOCATION" \
  --output none
echo "✓ Resource group created"

# Create Event Grid Topic
echo "Creating Event Grid topic '$TOPIC_NAME'..."
az eventgrid topic create \
  --name "$TOPIC_NAME" \
  --resource-group "$RESOURCE_GROUP" \
  --location "$LOCATION" \
  --output none
echo "✓ Event Grid topic created"

# Get topic credentials
echo "Retrieving topic credentials..."
TOPIC_ENDPOINT=$(az eventgrid topic show \
  --name "$TOPIC_NAME" \
  --resource-group "$RESOURCE_GROUP" \
  --query "endpoint" \
  --output tsv)

TOPIC_KEY=$(az eventgrid topic key list \
  --name "$TOPIC_NAME" \
  --resource-group "$RESOURCE_GROUP" \
  --query "key1" \
  --output tsv)

echo "✓ Topic credentials retrieved"

# Full setup includes namespace
if [ "$SETUP_TYPE" == "2" ]; then
    echo ""
    echo "Creating Event Grid namespace '$NAMESPACE_NAME'..."
    az eventgrid namespace create \
      --name "$NAMESPACE_NAME" \
      --resource-group "$RESOURCE_GROUP" \
      --location "$LOCATION" \
      --topic-spaces-configuration "{state:Enabled}" \
      --output none
    echo "✓ Namespace created"

    echo "Creating namespace topic '$NAMESPACE_TOPIC_NAME'..."
    az eventgrid namespace topic create \
      --namespace-name "$NAMESPACE_NAME" \
      --resource-group "$RESOURCE_GROUP" \
      --name "$NAMESPACE_TOPIC_NAME" \
      --output none
    echo "✓ Namespace topic created"

    echo "Creating topic subscription '$SUBSCRIPTION_NAME'..."
    az eventgrid namespace topic subscription create \
      --namespace-name "$NAMESPACE_NAME" \
      --resource-group "$RESOURCE_GROUP" \
      --topic-name "$NAMESPACE_TOPIC_NAME" \
      --name "$SUBSCRIPTION_NAME" \
      --delivery-mode Queue \
      --output none
    echo "✓ Subscription created"

    # Get namespace credentials
    echo "Retrieving namespace credentials..."
    NAMESPACE_HOSTNAME=$(az eventgrid namespace show \
      --name "$NAMESPACE_NAME" \
      --resource-group "$RESOURCE_GROUP" \
      --query "topicsConfiguration.hostname" \
      --output tsv)
    
    NAMESPACE_ENDPOINT="https://$NAMESPACE_HOSTNAME"

    NAMESPACE_KEY=$(az eventgrid namespace key list \
      --namespace-name "$NAMESPACE_NAME" \
      --resource-group "$RESOURCE_GROUP" \
      --query "key1" \
      --output tsv)
    
    echo "✓ Namespace credentials retrieved"
fi

# Display results
echo ""
echo "╔════════════════════════════════════════════════════════╗"
echo "║   Setup Complete!                                      ║"
echo "╚════════════════════════════════════════════════════════╝"
echo ""
echo "Copy these values to your appsettings.json:"
echo ""
echo "{"
echo "  \"EventGrid\": {"
echo "    \"TopicEndpoint\": \"$TOPIC_ENDPOINT\","
echo "    \"TopicKey\": \"$TOPIC_KEY\","

if [ "$SETUP_TYPE" == "2" ]; then
    echo "    \"NamespaceEndpoint\": \"$NAMESPACE_ENDPOINT\","
    echo "    \"TopicName\": \"$NAMESPACE_TOPIC_NAME\","
    echo "    \"SubscriptionName\": \"$SUBSCRIPTION_NAME\""
else
    echo "    \"NamespaceEndpoint\": \"\","
    echo "    \"TopicName\": \"\","
    echo "    \"SubscriptionName\": \"\""
fi

echo "  }"
echo "}"
echo ""

# Optionally update appsettings.json automatically
read -p "Update appsettings.json automatically? (y/n): " UPDATE_CONFIG

if [ "$UPDATE_CONFIG" == "y" ] || [ "$UPDATE_CONFIG" == "Y" ]; then
    if [ -f "appsettings.json" ]; then
        # Backup original
        cp appsettings.json appsettings.json.backup
        
        # Update file
        cat > appsettings.json <<EOF
{
  "EventGrid": {
    "TopicEndpoint": "$TOPIC_ENDPOINT",
    "TopicKey": "$TOPIC_KEY",
    "NamespaceEndpoint": "${NAMESPACE_ENDPOINT:-}",
    "TopicName": "${NAMESPACE_TOPIC_NAME:-}",
    "SubscriptionName": "${SUBSCRIPTION_NAME:-}"
  }
}
EOF
        echo "✓ appsettings.json updated (backup saved as appsettings.json.backup)"
    else
        echo "⚠ appsettings.json not found in current directory"
    fi
fi

echo ""
echo "Resource Group: $RESOURCE_GROUP"
echo ""
echo "To delete all resources later, run:"
echo "  az group delete --name $RESOURCE_GROUP --yes --no-wait"
echo ""
