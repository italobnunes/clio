#!/bin/sh
# Backup diário: pg_dump no formato custom (comprimido, restaura tabela a tabela), SHA-256 ao
# lado, envio para o bucket e limpeza dos que passaram da retenção. Agendar 1x por dia (cron do
# VPS, cron do host ou job agendado); um erro sai com código diferente de zero para o alerta.
. /usr/local/bin/clio-backup/comum.sh
: "${CLIO_BANCO_URL:?defina CLIO_BANCO_URL}"

nome="clio-$(date -u +%Y%m%dT%H%M%SZ).dump"
arquivo="/tmp/$nome"
trap 'rm -f "$arquivo" "$arquivo.sha256"' EXIT

registrar "pg_dump -> $nome"
pg_dump --dbname="$CLIO_BANCO_URL" --format=custom --compress=9 --no-owner --no-privileges --file="$arquivo"
sha256sum "$arquivo" | sed "s#/tmp/##" > "$arquivo.sha256"
registrar "tamanho: $(du -h "$arquivo" | cut -f 1)"

s3 cp --only-show-errors "$arquivo" "s3://$BACKUP_S3_BUCKET/$BACKUP_PREFIXO$nome"
s3 cp --only-show-errors "$arquivo.sha256" "s3://$BACKUP_S3_BUCKET/$BACKUP_PREFIXO$nome.sha256"
registrar "enviado para s3://$BACKUP_S3_BUCKET/$BACKUP_PREFIXO$nome"

limite="clio-$(date -u -d "@$(( $(date +%s) - BACKUP_DIAS_RETENCAO * 86400 ))" +%Y%m%dT%H%M%SZ).dump"
for antigo in $(listar_backups); do
  if [ "$antigo" \< "$limite" ]; then
    s3 rm --only-show-errors "s3://$BACKUP_S3_BUCKET/$BACKUP_PREFIXO$antigo"
    s3 rm --only-show-errors "s3://$BACKUP_S3_BUCKET/$BACKUP_PREFIXO$antigo.sha256"
    registrar "removido (mais de $BACKUP_DIAS_RETENCAO dias): $antigo"
  fi
done
registrar "backup concluído"
