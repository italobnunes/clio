#!/bin/sh
# Restaura um backup ("ultimo" ou o nome do arquivo) num banco VAZIO (CLIO_BANCO_DESTINO).
# Para restaurar a produção: criar um banco novo, restaurar nele, conferir com o ensaio e só
# então apontar a API para ele. Nunca restaura por cima de um banco com tabelas.
. /usr/local/bin/clio-backup/comum.sh
: "${CLIO_BANCO_DESTINO:?defina CLIO_BANCO_DESTINO (um banco vazio)}"

tabelas="$(psql "$CLIO_BANCO_DESTINO" -Atc "select count(*) from information_schema.tables where table_schema not in ('pg_catalog','information_schema')")"
if [ "$tabelas" != "0" ]; then
  registrar "o banco de destino tem $tabelas tabelas: restaure num banco vazio"
  exit 1
fi

arquivo="/tmp/restaurar.dump"
trap 'rm -f "$arquivo" "$arquivo.sha256"' EXIT
baixar_backup "$arquivo" "${1:-ultimo}"

registrar "pg_restore de $BACKUP_BAIXADO"
pg_restore --dbname="$CLIO_BANCO_DESTINO" --no-owner --no-privileges --exit-on-error "$arquivo"
registrar "restaurado. Última migração: $(psql "$CLIO_BANCO_DESTINO" -Atc 'select migration_id from __ef_migrations order by migration_id desc limit 1')"
