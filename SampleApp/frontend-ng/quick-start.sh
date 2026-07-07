#!/bin/bash

# Colors for output
RED='\033[0;31m'
GREEN='\033[0;32m'
YELLOW='\033[1;33m'
BLUE='\033[0;34m'
NC='\033[0m' # No Color

echo -e "${BLUE}=====================================${NC}"
echo -e "${BLUE}Angular Odds Dashboard - Quick Start${NC}"
echo -e "${BLUE}=====================================${NC}\n"

# Check if Node.js is installed
if ! command -v node &> /dev/null; then
    echo -e "${RED}✗ Node.js is not installed${NC}"
    echo "  Install from: https://nodejs.org/"
    exit 1
fi

NODE_VERSION=$(node -v)
echo -e "${GREEN}✓ Node.js found: $NODE_VERSION${NC}"

# Check if npm is installed
if ! command -v npm &> /dev/null; then
    echo -e "${RED}✗ npm is not installed${NC}"
    exit 1
fi

NPM_VERSION=$(npm -v)
echo -e "${GREEN}✓ npm found: $NPM_VERSION${NC}\n"

# Check if backend is running
echo -e "${YELLOW}Checking backend connection...${NC}"
if curl -s http://localhost:8080/api/odds > /dev/null 2>&1; then
    echo -e "${GREEN}✓ Backend is running on port 8080${NC}\n"
else
    echo -e "${YELLOW}⚠ Backend is not running on port 8080${NC}"
    echo "  Start it with: dotnet watch run --project SampleApp/BackEnd/BackEnd.csproj\n"
fi

# Install dependencies if node_modules doesn't exist
if [ ! -d "node_modules" ]; then
    echo -e "${YELLOW}Installing dependencies...${NC}"
    npm install
    if [ $? -eq 0 ]; then
        echo -e "${GREEN}✓ Dependencies installed${NC}\n"
    else
        echo -e "${RED}✗ Failed to install dependencies${NC}"
        exit 1
    fi
else
    echo -e "${GREEN}✓ Dependencies already installed${NC}\n"
fi

# Prompt user for next action
echo -e "${BLUE}=====================================${NC}"
echo -e "${BLUE}Available commands:${NC}"
echo -e "${BLUE}=====================================${NC}"
echo -e "  ${GREEN}npm start${NC}      - Start development server"
echo -e "  ${GREEN}npm run build${NC}  - Build for production"
echo -e "  ${GREEN}npm test${NC}       - Run tests"
echo ""
echo -e "Next step: ${GREEN}npm start${NC}"
echo -e "${BLUE}=====================================${NC}\n"

# Optional: auto-start if --start flag is provided
if [ "$1" = "--start" ] || [ "$1" = "-s" ]; then
    echo -e "${YELLOW}Starting development server...${NC}\n"
    npm start
fi
