#!/bin/sh
# Configuração comum. Variáveis:
#   CLIO_BANCO_URL            postgres://usuario:senha@host:5432/clio?sslmode=require (o banco de produção)
#   BACKUP_S3_BUCKET          bucket privado dos backups (nunca o das imagens, que é público)
#   BACKUP_S3_ENDPOINT        ex.: https://<conta>.r2.cloudflarestorage.com
#   AWS_ACCESS_KEY_ID / AWS_SECRET_ACCESS_KEY   token do R2 com acesso só a esse bucket
#   AWS_DEFAULT_REGION        "auto" no R2
#   BACKUP_PREFIXO            pasta dentro do bucket (padrão: postgres/)
#   BACKUP_DIAS_RETENCAO      quantos dias manter (padrão: 30)
set -eu

: "${BACKUP_S3_BUCKET:?defina BACKUP_S3_BUCKET}"
: "${BACKUP_S3_ENDPOINT:?defina BACKUP_S3_ENDPOINT}"
BACKUP_PREFIXO="${BACKUP_PREFIXO:-postgres/}"
BACKUP_DIAS_RETENCAO="${BACKUP_DIAS_RETENCAO:-30}"
export AWS_DEFAULT_REGION="${AWS_DEFAULT_REGION:-auto}"

registrar() { echo "$(date -u +%Y-%m-%dT%H:%M:%SZ) $*"; }

s3() { aws --endpoint-url "$BACKUP_S3_ENDPOINT" s3 "$@"; }

# Lista os backups (só o nome), do mais antigo ao mais novo: o nome traz a data, então a ordem
# alfabética é a cronológica.
listar_backups() {
  s3 ls "s3://$BACKUP_S3_BUCKET/$BACKUP_PREFIXO" | awk '{print $4}' | grep -E '^clio-[0-9]{8}T[0-9]{6}Z\.dump$' | sort
}

# Baixa um backup ("ultimo" ou o nome do arquivo) para $1 e confere o SHA-256 gravado junto.
baixar_backup() {
  destino="$1"
  nome="${2:-ultimo}"
  if [ "$nome" = "ultimo" ]; then
    nome="$(listar_backups | tail -n 1)"
    [ -n "$nome" ] || { registrar "nenhum backup em s3://$BACKUP_S3_BUCKET/$BACKUP_PREFIXO"; exit 1; }
  fi
  registrar "baixando $nome"
  s3 cp --only-show-errors "s3://$BACKUP_S3_BUCKET/$BACKUP_PREFIXO$nome" "$destino"
  s3 cp --only-show-errors "s3://$BACKUP_S3_BUCKET/$BACKUP_PREFIXO$nome.sha256" "$destino.sha256"
  esperado="$(cut -d ' ' -f 1 "$destino.sha256")"
  obtido="$(sha256sum "$destino" | cut -d ' ' -f 1)"
  [ "$esperado" = "$obtido" ] || { registrar "SHA-256 não confere: o arquivo está corrompido"; exit 1; }
  BACKUP_BAIXADO="$nome"
}
