#!/bin/sh
# Starts Mosquitto with one login for the collector and one for the server.
# The passwords come from the environment, so no password file is kept in the repository.
set -e

: "${COLLECTOR_PASSWORD:?Set COLLECTOR_PASSWORD}"
: "${SERVER_PASSWORD:?Set SERVER_PASSWORD}"

# Mosquitto wants these files to belong to its own user and to be closed to everyone else.
mkdir -p /mosquitto/private
cp /mosquitto/config/acl /mosquitto/private/acl
rm -f /mosquitto/private/passwords
touch /mosquitto/private/passwords
chmod 0700 /mosquitto/private
chmod 0600 /mosquitto/private/acl /mosquitto/private/passwords
mosquitto_passwd -b /mosquitto/private/passwords collector "$COLLECTOR_PASSWORD"
mosquitto_passwd -b /mosquitto/private/passwords server "$SERVER_PASSWORD"
chown -R mosquitto:mosquitto /mosquitto/private

exec mosquitto -c /mosquitto/config/mosquitto.conf
