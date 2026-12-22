/*
 * Service worker do Clio (docs/10 §5, entrega 1.14), escrito à mão: poucas estratégias, sem
 * dependência. O que ele faz:
 *  - páginas da área logada: rede primeiro; sem rede, a última versão guardada (ou /offline);
 *  - arquivos do build (/_next/static): cache primeiro (o nome muda a cada build);
 *  - capas e avatares: guardados ao aparecer, atualizados em segundo plano;
 *  - nada de POST, Server Actions, /api, RSC nem rotas de conta.
 * As páginas guardadas têm dados da pessoa: o cache delas é apagado ao sair da conta (mensagem
 * "limpar-dados" do app) e sempre que o navegador passa por /entrar, /cadastro ou /conta-excluida.
 */

const VERSAO = "v1";
const PAGINAS = `clio-paginas-${VERSAO}`;
const ESTATICOS = `clio-estaticos-${VERSAO}`;
const IMAGENS = `clio-imagens-${VERSAO}`;
const CACHES_ATUAIS = [PAGINAS, ESTATICOS, IMAGENS];

const PAGINA_OFFLINE = "/offline";
const ESPERA_REDE_MS = 4000;
const MAXIMO_PAGINAS = 120;
const MAXIMO_IMAGENS = 400;

/** Páginas que valem a pena ler sem rede. */
const PAGINAS_GUARDADAS = [/^\/$/, /^\/obras\/[0-9a-f-]{36}$/, /^\/catalogo(\/lancamentos)?$/, /^\/registrar$/, /^\/perfil$/, /^\/pergaminho$/];

/** Passar por aqui significa outra sessão (ou nenhuma): o que estava guardado não é mais desta pessoa. */
const PAGINAS_DE_SAIDA = [/^\/entrar$/, /^\/cadastro$/, /^\/conta-excluida$/];

const HOSTS_DE_IMAGEM = ["image.tmdb.org", "covers.openlibrary.org"];

self.addEventListener("install", (evento) => {
  evento.waitUntil(
    caches
      .open(PAGINAS)
      .then((cache) => cache.add(new Request(PAGINA_OFFLINE, { cache: "reload" })))
      .then(() => self.skipWaiting()),
  );
});

self.addEventListener("activate", (evento) => {
  evento.waitUntil(
    caches
      .keys()
      .then((nomes) => Promise.all(nomes.filter((n) => n.startsWith("clio-") && !CACHES_ATUAIS.includes(n)).map((n) => caches.delete(n))))
      .then(() => self.clients.claim()),
  );
});

self.addEventListener("message", (evento) => {
  if (evento.data?.tipo === "limpar-dados") evento.waitUntil(limparDados());
});

self.addEventListener("fetch", (evento) => {
  const { request } = evento;
  if (request.method !== "GET") return;
  const url = new URL(request.url);

  if (url.origin === self.location.origin) {
    if (url.pathname.startsWith("/_next/static/")) {
      evento.respondWith(cachePrimeiro(request, ESTATICOS));
      return;
    }
    if (request.mode === "navigate") {
      if (PAGINAS_DE_SAIDA.some((r) => r.test(url.pathname))) {
        evento.waitUntil(limparDados());
        return;
      }
      if (PAGINAS_GUARDADAS.some((r) => r.test(url.pathname))) {
        evento.respondWith(paginaRedePrimeiro(request));
        return;
      }
      // Outras páginas: só a rede, com a reserva offline se ela cair.
      evento.respondWith(fetch(request).catch(() => paginaOffline()));
      return;
    }
    return;
  }

  if (request.destination === "image" && (HOSTS_DE_IMAGEM.includes(url.hostname) || ehArmazenamento(url))) {
    evento.respondWith(imagemDoCache(request, evento));
  }
});

/** Capas e avatares enviados ficam no armazenamento S3: caminhos /capas/ e /avatares/. */
function ehArmazenamento(url) {
  return /\/(capas|avatares)\/[0-9a-f-]{36}\//.test(url.pathname);
}

async function limparDados() {
  await caches.delete(PAGINAS);
  const cache = await caches.open(PAGINAS);
  await cache.add(new Request(PAGINA_OFFLINE, { cache: "reload" })).catch(() => undefined);
}

async function paginaOffline() {
  return (await caches.match(PAGINA_OFFLINE)) ?? new Response("Sem conexão.", { status: 503, headers: { "Content-Type": "text/plain; charset=utf-8" } });
}

/**
 * Rede primeiro, com prazo: com rede lenta, a versão guardada aparece em vez de uma tela branca.
 * Só guarda respostas 200 que não vieram de redirecionamento (ex.: sessão vencida → /entrar).
 */
async function paginaRedePrimeiro(request) {
  const cache = await caches.open(PAGINAS);
  const rede = fetch(request).then(async (resposta) => {
    if (resposta.ok && !resposta.redirected && resposta.type === "basic") {
      await cache.put(request, resposta.clone());
      aparar(PAGINAS, MAXIMO_PAGINAS);
    }
    return resposta;
  });

  const prazo = new Promise((resolver) => setTimeout(resolver, ESPERA_REDE_MS, null));
  try {
    const primeira = await Promise.race([rede, prazo]);
    if (primeira) return primeira;
    const guardada = await guardadaPara(cache, request);
    return guardada ?? (await rede);
  } catch {
    return (await guardadaPara(cache, request)) ?? (await paginaOffline());
  }
}

/** A mesma URL; se não houver, a mesma página com outros filtros (ex.: "/?status=concluido" → "/"). */
async function guardadaPara(cache, request) {
  return (await cache.match(request)) ?? (await cache.match(request, { ignoreSearch: true }));
}

async function cachePrimeiro(request, nome) {
  const guardada = await caches.match(request);
  if (guardada) return guardada;
  const resposta = await fetch(request);
  if (resposta.ok) {
    const cache = await caches.open(nome);
    await cache.put(request, resposta.clone());
  }
  return resposta;
}

/** Mostra a guardada na hora e atualiza em segundo plano. Imagens de outro domínio vêm opacas: guarda assim mesmo. */
async function imagemDoCache(request, evento) {
  const cache = await caches.open(IMAGENS);
  const guardada = await cache.match(request);
  const rede = fetch(request)
    .then(async (resposta) => {
      if (resposta.ok || resposta.type === "opaque") {
        await cache.put(request, resposta.clone());
        aparar(IMAGENS, MAXIMO_IMAGENS);
      }
      return resposta;
    })
    .catch(() => undefined);
  if (guardada) {
    evento.waitUntil(rede);
    return guardada;
  }
  return (await rede) ?? new Response(null, { status: 504 });
}

/** Tira as entradas mais antigas quando o cache passa do limite. */
async function aparar(nome, maximo) {
  const cache = await caches.open(nome);
  const chaves = await cache.keys();
  const excesso = chaves.length - maximo;
  for (let i = 0; i < excesso; i++) await cache.delete(chaves[i]);
}
