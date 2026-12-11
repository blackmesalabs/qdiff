#!/usr/bin/env sh
dotnet run --project "$(dirname "$0")/qdiff.csproj" -- "$@"
