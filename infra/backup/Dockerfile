# Backups do Postgres do Clio (docs/10 §7): pg_dump diário para um bucket S3 (R2 em produção),
# restauração e ensaio de restauração. Mesma versão principal do Postgres do servidor.
#   docker build -t clio-backup infra/backup
#   docker run --rm --env-file backup.env clio-backup backup
#   docker run --rm --env-file backup.env clio-backup ensaiar
#   docker run --rm --env-file backup.env -e CLIO_BANCO_DESTINO=... clio-backup restaurar [arquivo|ultimo]
FROM postgres:17-alpine
RUN apk add --no-cache aws-cli
COPY comum.sh backup.sh restaurar.sh ensaiar.sh /usr/local/bin/clio-backup/
RUN chmod +x /usr/local/bin/clio-backup/*.sh
ENV AWS_REQUEST_CHECKSUM_CALCULATION=when_required \
    AWS_RESPONSE_CHECKSUM_VALIDATION=when_required
ENTRYPOINT ["/bin/sh", "-c", "comando=\"$1\"; shift; exec /usr/local/bin/clio-backup/\"${comando:-backup}\".sh \"$@\"", "--"]
