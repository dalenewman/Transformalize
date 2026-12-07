#!/bin/bash

# docker buildx create --driver=docker-container --name=container

version="2.0.0-preview.1"
build="mcr.microsoft.com/dotnet/sdk:10.0"
base="mcr.microsoft.com/dotnet/runtime:10.0"
name="transformalize.cli"

regular_tags=(-t "dalenewman/$name:$version")
alpine_tags=(-t "dalenewman/$name:$version-alpine")
if [[ $version =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]]; then
  regular_tags+=(-t "dalenewman/$name:latest")
  alpine_tags+=(-t "dalenewman/$name:latest-alpine")
fi

docker buildx build --builder=container \
  --platform=linux/amd64,linux/arm64 \
  -f "./src/CLI/Dockerfile" \
  --force-rm \
  "${regular_tags[@]}" \
  --build-arg BASE_IMAGE=$base \
  --build-arg BUILD_IMAGE=$build \
  --push .

build="mcr.microsoft.com/dotnet/sdk:10.0-alpine"
base="mcr.microsoft.com/dotnet/runtime:10.0-alpine"

docker buildx build --builder=container \
  --platform=linux/amd64,linux/arm64 \
  -f "./src/CLI/Dockerfile" \
  --force-rm \
  "${alpine_tags[@]}" \
  --build-arg BASE_IMAGE=$base \
  --build-arg BUILD_IMAGE=$build \
  --push .
