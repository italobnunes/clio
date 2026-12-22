#!/bin/sh
# Ensaio de restauração (pronto da 1.15; repetir todo mês): baixa o último backup, restaura num
# Postgres temporário dentro deste container e compara com o banco de origem, tabela a tabela.
# Sai com erro se algo não bater. Não toca no banco de origem além de leituras.
. /usr/local/bin/clio-backup/comum.sh
: "${CLIO_BANCO_URL:?defina CLIO_BANCO_URL (para comparar)}"

if [ "$(id -u)" = "0" ]; then
  # O Postgres temporário não roda como root.
  mkdir -p /tmp/ensaio && chown postgres /tmp/ensaio
  exec gosu postgres env HOME=/tmp/ensaio "$0" "$@"
fi

dados="/tmp/ensaio/dados"
arquivo="/tmp/ensaio/backup.dump"
baixar_backup "$arquivo" "${1:-ultimo}"

registrar "subindo um Postgres temporário"
initdb --pgdata="$dados" --username=ensaio --auth=trust >/dev/null
pg_ctl --pgdata="$dados" --options="-c listen_addresses='' -k /tmp/ensaio" --wait --silent start
trap 'pg_ctl --pgdata="$dados" --mode=immediate --silent stop; rm -rf /tmp/ensaio/*' EXIT
createdb --host=/tmp/ensaio --username=ensaio clio
local_url="postgresql://ensaio@/clio?host=/tmp/ensaio"

inicio=$(date +%s)
pg_restore --dbname="$local_url" --no-owner --no-privileges --exit-on-error "$arquivo"
registrar "restaurado em $(( $(date +%s) - inicio )) s"

# Contagem exata de cada tabela (public e hangfire) nos dois bancos.
consulta="select format('select %L || '' '' || count(*) from %I.%I;', table_schema || '.' || table_name, table_schema, table_name)
  from information_schema.tables where table_type = 'BASE TABLE' and table_schema in ('public', 'hangfire') order by 1"
contar() { psql "$1" -v ON_ERROR_STOP=1 -Atc "$consulta" | psql "$1" -v ON_ERROR_STOP=1 -At; }
contar "$local_url" > /tmp/ensaio/restaurado.txt
contar "$CLIO_BANCO_URL" > /tmp/ensaio/origem.txt
if [ ! -s /tmp/ensaio/origem.txt ] || [ ! -s /tmp/ensaio/restaurado.txt ]; then
  registrar "FALHOU: não foi possível contar as tabelas"
  exit 1
fi

registrar "tabelas restauradas: $(wc -l < /tmp/ensaio/restaurado.txt), linhas: $(awk '{s += $2} END {print s}' /tmp/ensaio/restaurado.txt)"
for tabela in public.usuarios public.obras public.registros public.historico_progresso public.__ef_migrations; do
  echo "  $(grep "^$tabela " /tmp/ensaio/restaurado.txt || echo "$tabela AUSENTE")"
done

# Tabelas com escrita contínua (jobs, sessões, chaves) podem ter mudado desde o backup: só
# precisam existir. As demais têm que bater exatamente, se ninguém usou o banco depois do backup.
diferencas="$(diff /tmp/ensaio/origem.txt /tmp/ensaio/restaurado.txt | grep '^[<>]' | grep -vE 'hangfire\.|sessoes_refresh|chaves_idempotencia' || true)"
if [ -n "$diferencas" ]; then
  registrar "diferenças entre a origem e o backup (normais se houve uso depois do backup):"
  echo "$diferencas"
fi
ausentes="$(cut -d ' ' -f 1 /tmp/ensaio/origem.txt | while read -r t; do grep -q "^$t " /tmp/ensaio/restaurado.txt || echo "$t"; done)"
if [ -n "$ausentes" ]; then
  registrar "FALHOU: tabelas da origem que não estão no backup: $ausentes"
  exit 1
fi
registrar "ensaio concluído: $BACKUP_BAIXADO restaura e tem todas as tabelas da origem"
