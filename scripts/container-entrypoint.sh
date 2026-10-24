#!/bin/sh
set -eu

if [ "$#" -gt 0 ]; then
  exec dotnet OfficeHelpdesk.Api.dll "$@"
fi
if [ "${APPLY_MIGRATIONS:-false}" = "true" ]; then
  dotnet OfficeHelpdesk.Api.dll --migrate
fi
if [ "${SEED_DEMO:-false}" = "true" ]; then
  dotnet OfficeHelpdesk.Api.dll --seed-demo
fi
exec dotnet OfficeHelpdesk.Api.dll --urls "http://0.0.0.0:${PORT:-8080}"
