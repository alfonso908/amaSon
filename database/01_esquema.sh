#!/bin/bash
# El esquema no lleva SET NAMES: sin esto el cliente del contenedor lo lee como latin1 y rompe las tildes
set -e
mysql --default-character-set=utf8mb4 -uroot -p"$MYSQL_ROOT_PASSWORD" "$MYSQL_DATABASE" < /amason/esquema.sql
