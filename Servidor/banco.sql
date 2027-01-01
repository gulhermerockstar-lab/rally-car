-- Rally Car: contas (gamertag e senha), progresso e salas, para o Supabase (PostgreSQL).
-- Cole tudo no SQL Editor do Supabase e aperte Run. Pode rodar de novo sem perder contas.
--
-- As tabelas ficam no esquema "interno", que a internet não enxerga. O jogo só conversa com as funções
-- "rally_..." do fim deste arquivo, e cada uma confere a sessão antes de responder.
-- Senhas são guardadas com bcrypt e as sessões só como resumo (sha256): nem quem abre o banco consegue lê-las.

create schema if not exists extensions;
create extension if not exists pgcrypto with schema extensions;
create schema if not exists interno;
revoke all on schema interno from public;

create table if not exists interno.contas (
  id uuid primary key default gen_random_uuid(),
  gamertag text not null,
  senha text not null,
  admin boolean not null default false,
  trocar_senha boolean not null default false,
  dados text not null default '',
  revisao integer not null default 0,
  criada timestamptz not null default now()
);
-- Pode explodir o carro dos outros pelo menu. Liga-se à mão, só na conta escolhida.
alter table interno.contas add column if not exists poder boolean not null default false;
create unique index if not exists contas_gamertag on interno.contas (lower(gamertag));

create table if not exists interno.sessoes (
  resumo bytea primary key,
  conta uuid not null references interno.contas on delete cascade,
  expira timestamptz not null
);
create index if not exists sessoes_conta on interno.sessoes (conta);

-- Tentativas de entrada e de cadastro, para barrar quem fica chutando senha.
create table if not exists interno.tentativas (tipo text not null, origem text not null, quando timestamptz not null default now());
create index if not exists tentativas_busca on interno.tentativas (tipo, origem, quando);

create table if not exists interno.salas (
  codigo text primary key,
  chave text not null,
  dono uuid not null references interno.contas on delete cascade,
  mapa text not null default 'neve',
  contato boolean not null default true,
  publica boolean not null default true,
  correndo boolean not null default false,
  corrida integer not null default 0,
  participantes jsonb not null default '[]',
  expulsos uuid[] not null default '{}',
  criada timestamptz not null default now()
);

create table if not exists interno.sala_jogadores (
  conta uuid primary key references interno.contas on delete cascade,
  codigo text not null references interno.salas on delete cascade,
  lugar smallint not null check (lugar between 0 and 3),
  carro text not null,
  visual text not null,
  pronto boolean not null default true,
  visto timestamptz not null default now(),
  unique (codigo, lugar)
);

-- Ajustes da sala: 'corrida' ou 'livre' (passeio no mapa), voltas (0 = as do mapa), adversários do computador e a força deles.
alter table interno.salas add column if not exists modo text not null default 'corrida' check (modo in ('corrida', 'livre'));
alter table interno.salas add column if not exists voltas smallint not null default 0 check (voltas in (0, 1, 2, 3, 5, 10));
alter table interno.salas add column if not exists npcs smallint not null default 0 check (npcs between 0 and 6);
alter table interno.salas add column if not exists nivel smallint not null default 1 check (nivel between 0 and 2);

alter table interno.contas enable row level security;
alter table interno.sessoes enable row level security;
alter table interno.tentativas enable row level security;
alter table interno.salas enable row level security;
alter table interno.sala_jogadores enable row level security;

-- ------------------------------------------------------------ peças internas
create or replace function interno.erro(texto text) returns jsonb language sql immutable set search_path = '' as
$$ select jsonb_build_object('erro', texto) $$;

create or replace function interno.origem() returns text language plpgsql stable set search_path = '' as $$
declare h json;
begin
  h := nullif(current_setting('request.headers', true), '')::json;
  return coalesce(h->>'cf-connecting-ip', trim(split_part(h->>'x-forwarded-for', ',', 1)), 'local');
exception when others then return 'local';
end $$;

create or replace function interno.muitas(p_tipo text, p_origem text, limite integer, janela interval) returns boolean
language sql stable set search_path = '' as
$$ select count(*) >= limite from interno.tentativas where tipo = p_tipo and origem = p_origem and quando > now() - janela $$;

create or replace function interno.anotar(p_tipo text, p_origem text) returns void language plpgsql set search_path = '' as $$
begin
  delete from interno.tentativas where quando < now() - interval '1 day';
  insert into interno.tentativas (tipo, origem) values (p_tipo, p_origem);
end $$;

create or replace function interno.abrir_sessao(p_conta uuid) returns text language plpgsql set search_path = '' as $$
declare t text := encode(extensions.gen_random_bytes(32), 'hex');
begin
  delete from interno.sessoes where expira < now();
  insert into interno.sessoes values (extensions.digest(t, 'sha256'), p_conta, now() + interval '60 days');
  return t;
end $$;

-- Quem é o dono desta sessão. Conta que ainda precisa trocar a senha não pode fazer mais nada.
create or replace function interno.quem(p_token text, aceita_troca boolean default false) returns interno.contas
language plpgsql stable set search_path = '' as $$
declare c interno.contas;
begin
  select k.* into c from interno.sessoes s join interno.contas k on k.id = s.conta
   where s.resumo = extensions.digest(coalesce(p_token, ''), 'sha256') and s.expira > now();
  if c.id is not null and c.trocar_senha and not aceita_troca then return null; end if;
  return c;
end $$;

create or replace function interno.resposta(c interno.contas, p_token text) returns jsonb language sql stable set search_path = '' as $$
  select jsonb_build_object('gamertag', c.gamertag, 'admin', c.admin, 'poder', c.poder, 'trocar_senha', c.trocar_senha, 'revisao', c.revisao,
    'dados', case when c.trocar_senha then '' else c.dados end, 'token', p_token)
$$;

create or replace function interno.senha_ruim(p_senha text, p_gamertag text) returns text language sql immutable set search_path = '' as $$
  select case
    when p_senha is null or length(p_senha) < 8 then 'A senha precisa ter 8 letras ou números, no mínimo.'
    when octet_length(p_senha) > 72 then 'A senha é grande demais.'
    when lower(p_senha) = lower(p_gamertag) then 'A senha não pode ser igual ao gamertag.'
    when lower(p_senha) in ('12345678', '123456789', 'password', 'senha123', 'admin123', 'qwertyui', '11111111', '00000000') then 'Essa senha é fácil de adivinhar. Escolha outra.'
  end
$$;

-- Tira quem sumiu e apaga ou passa adiante a sala.
create or replace function interno.arrumar(p_codigo text) returns void language plpgsql set search_path = '' as $$
declare novo uuid;
begin
  perform 1 from interno.salas where codigo = p_codigo for update;
  delete from interno.sala_jogadores where codigo = p_codigo and visto < now() - interval '25 seconds';
  if not exists (select 1 from interno.sala_jogadores where codigo = p_codigo) then
    delete from interno.salas where codigo = p_codigo;
    return;
  end if;
  if not exists (select 1 from interno.salas s join interno.sala_jogadores j on j.codigo = s.codigo and j.conta = s.dono where s.codigo = p_codigo) then
    select j.conta into novo from interno.sala_jogadores j join interno.contas c on c.id = j.conta where j.codigo = p_codigo order by c.admin desc, j.lugar limit 1;
    update interno.salas set dono = novo where codigo = p_codigo;
  end if;
  -- "Correndo" quer dizer que alguém ainda não voltou para a sala.
  update interno.salas set correndo = exists (select 1 from interno.sala_jogadores where codigo = p_codigo and not pronto) where codigo = p_codigo;
end $$;

create or replace function interno.largar(p_conta uuid) returns void language plpgsql set search_path = '' as $$
declare c text;
begin
  delete from interno.sala_jogadores where conta = p_conta returning codigo into c;
  if c is not null then perform interno.arrumar(c); end if;
end $$;

create or replace function interno.ver_sala(p_codigo text, c interno.contas) returns jsonb language sql stable set search_path = '' as $$
  select jsonb_build_object('codigo', s.codigo, 'chave', s.chave, 'mapa', s.mapa, 'contato', s.contato, 'publica', s.publica,
    'modo', s.modo, 'voltas', s.voltas, 'npcs', s.npcs, 'nivel', s.nivel,
    'corrida', s.corrida, 'correndo', s.correndo, 'participantes', s.participantes, 'lugar', eu.lugar, 'manda', s.dono = c.id or c.admin,
    'jogadores', (select jsonb_agg(jsonb_build_object('lugar', j.lugar, 'gamertag', k.gamertag, 'admin', k.admin, 'poder', k.poder, 'dono', s.dono = k.id,
        'carro', j.carro, 'visual', j.visual, 'pronto', j.pronto) order by j.lugar)
      from interno.sala_jogadores j join interno.contas k on k.id = j.conta where j.codigo = s.codigo))
  from interno.salas s join interno.sala_jogadores eu on eu.codigo = s.codigo and eu.conta = c.id where s.codigo = p_codigo
$$;

create or replace function interno.carro_ok(p_carro text, p_visual text) returns boolean language sql immutable set search_path = '' as
$$ select p_carro ~ '^[a-z]{2,20}$' and p_visual ~ '^[0-9]{1,2}(,[0-9]{1,2}){9}((,[0-9]{1,2}){6})?$' $$;

create or replace function interno.mapa_ok(p_mapa text) returns boolean language sql immutable set search_path = '' as
$$ select p_mapa in ('neve', 'serra', 'terra', 'aberto', 'litoral', 'canion', 'outono', 'neon', 'mundo') $$;

-- O mundo aberto é só para explorar: a sala dele nunca é de corrida.
create or replace function interno.mundo_livre() returns trigger language plpgsql set search_path = '' as $$
begin
  if new.mapa = 'mundo' then new.modo := 'livre'; end if;
  return new;
end $$;
drop trigger if exists mundo_livre on interno.salas;
create trigger mundo_livre before insert or update on interno.salas for each row execute function interno.mundo_livre();

-- ------------------------------------------------------------ contas
create or replace function public.rally_criar_conta(p_gamertag text, p_senha text) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare c interno.contas; ruim text; ip text := interno.origem();
begin
  p_gamertag := trim(coalesce(p_gamertag, ''));
  if p_gamertag !~ '^[A-Za-z0-9_]{3,16}$' then return interno.erro('O gamertag usa de 3 a 16 letras, números ou _.'); end if;
  ruim := interno.senha_ruim(p_senha, p_gamertag);
  if ruim is not null then return interno.erro(ruim); end if;
  if interno.muitas('cadastro', ip, 6, interval '1 hour') then return interno.erro('Muitas contas criadas agora há pouco. Tente mais tarde.'); end if;
  insert into interno.contas (gamertag, senha) values (p_gamertag, extensions.crypt(p_senha, extensions.gen_salt('bf', 10)))
    on conflict (lower(gamertag)) do nothing returning * into c;
  if c.id is null then return interno.erro('Esse gamertag já tem dono.'); end if;
  perform interno.anotar('cadastro', ip);
  return interno.resposta(c, interno.abrir_sessao(c.id));
end $$;

create or replace function public.rally_entrar(p_gamertag text, p_senha text) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare c interno.contas; ip text := interno.origem(); alvo text := left(lower(trim(coalesce(p_gamertag, ''))), 32); certa boolean;
begin
  -- O limite vale por endereço: ninguém consegue trancar a conta dos outros errando de propósito.
  if interno.muitas('entrada', ip || ' ' || alvo, 8, interval '10 minutes') or interno.muitas('entrada', ip, 40, interval '10 minutes') then
    return interno.erro('Muitas tentativas. Espere 10 minutos.');
  end if;
  select * into c from interno.contas where lower(gamertag) = alvo;
  -- Gasta o mesmo tempo quando a conta não existe.
  certa := extensions.crypt(left(coalesce(p_senha, ''), 200), coalesce(c.senha, '$2a$10$abcdefghijklmnopqrstuuyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyy')) = c.senha;
  if c.id is null or not coalesce(certa, false) then
    perform interno.anotar('entrada', ip || ' ' || alvo);
    perform interno.anotar('entrada', ip);
    return interno.erro('Gamertag ou senha errados.');
  end if;
  return interno.resposta(c, interno.abrir_sessao(c.id));
end $$;

create or replace function public.rally_minha_conta(p_token text) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare c interno.contas := interno.quem(p_token, true);
begin
  if c.id is null then return interno.erro('sessao'); end if;
  return interno.resposta(c, p_token);
end $$;

create or replace function public.rally_trocar_senha(p_token text, p_atual text, p_nova text) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare c interno.contas := interno.quem(p_token, true); ruim text;
begin
  if c.id is null then return interno.erro('sessao'); end if;
  if interno.muitas('troca', c.id::text, 8, interval '10 minutes') then return interno.erro('Muitas tentativas. Espere 10 minutos.'); end if;
  if extensions.crypt(left(coalesce(p_atual, ''), 200), c.senha) <> c.senha then
    perform interno.anotar('troca', c.id::text);
    return interno.erro('A senha atual não confere.');
  end if;
  if p_nova = p_atual then return interno.erro('A senha nova precisa ser diferente da atual.'); end if;
  ruim := interno.senha_ruim(p_nova, c.gamertag);
  if ruim is not null then return interno.erro(ruim); end if;
  update interno.contas set senha = extensions.crypt(p_nova, extensions.gen_salt('bf', 10)), trocar_senha = false where id = c.id returning * into c;
  -- Derruba os outros aparelhos: quem tinha a senha antiga perde o acesso.
  delete from interno.sessoes where conta = c.id;
  return interno.resposta(c, interno.abrir_sessao(c.id));
end $$;

create or replace function public.rally_sair(p_token text) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare c interno.contas := interno.quem(p_token, true);
begin
  if c.id is not null then perform interno.fila(); perform interno.largar(c.id); end if;
  delete from interno.sessoes where resumo = extensions.digest(coalesce(p_token, ''), 'sha256');
  return '{"ok":true}';
end $$;

-- Apaga a conta de vez: progresso, sessões e lugar na sala vão junto (on delete cascade). Exigência da Play Store.
create or replace function public.rally_excluir_conta(p_token text, p_senha text) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare c interno.contas := interno.quem(p_token, true);
begin
  if c.id is null then return interno.erro('sessao'); end if;
  if c.admin then return interno.erro('Conta de administrador não pode ser excluída pelo jogo.'); end if;
  if interno.muitas('troca', c.id::text, 8, interval '10 minutes') then return interno.erro('Muitas tentativas. Espere 10 minutos.'); end if;
  if extensions.crypt(left(coalesce(p_senha, ''), 200), c.senha) <> c.senha then
    perform interno.anotar('troca', c.id::text);
    return interno.erro('A senha não confere.');
  end if;
  perform interno.fila();
  perform interno.largar(c.id);
  delete from interno.contas where id = c.id;
  return '{"ok":true}';
end $$;

-- p_revisao é a versão que o aparelho conhece. Se outro aparelho gravou depois dela, nada é trocado: volta a conta atual e o
-- jogo junta as duas. Sem p_revisao (versões antigas do jogo), grava por cima como antes.
drop function if exists public.rally_salvar(text, text);
create or replace function public.rally_salvar(p_token text, p_dados text, p_revisao integer default null) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare c interno.contas := interno.quem(p_token); r integer;
begin
  if c.id is null then return interno.erro('sessao'); end if;
  if p_dados is null or length(p_dados) > 8000 or p_dados !~ '^rally\.moedas=[0-9]{1,8}(\n|$)' then return interno.erro('Progresso inválido.'); end if;
  update interno.contas set dados = p_dados, revisao = revisao + 1 where id = c.id and (p_revisao is null or revisao = p_revisao) returning revisao into r;
  if r is null then
    select k.* into c from interno.contas k where k.id = c.id;
    return interno.resposta(c, p_token) || jsonb_build_object('conflito', true);
  end if;
  return jsonb_build_object('revisao', r);
end $$;

-- ------------------------------------------------------------ salas
-- Mudanças de sala entram em fila (uma por vez, cerca de 1 ms cada): duas pessoas agindo juntas nunca se travam.
create or replace function interno.fila() returns void language sql volatile set search_path = '' as $$ select pg_advisory_xact_lock(7301) $$;

create or replace function public.rally_salas(p_token text) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare c interno.contas := interno.quem(p_token); s text;
begin
  if c.id is null then return interno.erro('sessao'); end if;
  perform interno.fila();
  for s in select distinct codigo from interno.sala_jogadores where visto < now() - interval '25 seconds' limit 20 loop perform interno.arrumar(s); end loop;
  -- O administrador também vê as salas fechadas ao público.
  return jsonb_build_object('salas', coalesce((select jsonb_agg(x) from (
    select s2.codigo, s2.mapa, s2.modo, s2.npcs, s2.publica, s2.correndo, k.gamertag as dono, k.admin,
      (select count(*) from interno.sala_jogadores j where j.codigo = s2.codigo) as jogadores
    from interno.salas s2 join interno.contas k on k.id = s2.dono where s2.publica or c.admin order by s2.criada desc limit 30) x), '[]'));
end $$;

drop function if exists public.rally_criar_sala(text, text, boolean, text, text);
create or replace function public.rally_criar_sala(p_token text, p_mapa text, p_publica boolean, p_carro text, p_visual text, p_modo text default 'corrida') returns jsonb
language plpgsql security definer set search_path = '' as $$
declare c interno.contas := interno.quem(p_token); cod text; letras text := 'ABCDEFGHJKLMNPQRSTUVWXYZ23456789'; b bytea;
begin
  if c.id is null then return interno.erro('sessao'); end if;
  perform interno.fila();
  if not interno.mapa_ok(p_mapa) or not interno.carro_ok(p_carro, p_visual) then return interno.erro('Carro ou mapa inválido.'); end if;
  if p_modo is null or p_modo not in ('corrida', 'livre') then return interno.erro('Modo inválido.'); end if;
  perform interno.largar(c.id);
  loop
    b := extensions.gen_random_bytes(5);
    cod := '';
    for i in 0..4 loop cod := cod || substr(letras, get_byte(b, i) % 32 + 1, 1); end loop;
    insert into interno.salas (codigo, chave, dono, mapa, publica, modo) values (cod, encode(extensions.gen_random_bytes(12), 'hex'), c.id, p_mapa, coalesce(p_publica, true), p_modo) on conflict do nothing;
    exit when found;
  end loop;
  insert into interno.sala_jogadores (conta, codigo, lugar, carro, visual) values (c.id, cod, 0, p_carro, p_visual);
  return interno.ver_sala(cod, c);
end $$;

create or replace function public.rally_entrar_sala(p_token text, p_codigo text, p_carro text, p_visual text) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare c interno.contas := interno.quem(p_token); s interno.salas; vaga smallint; cod text := upper(trim(coalesce(p_codigo, '')));
begin
  if c.id is null then return interno.erro('sessao'); end if;
  perform interno.fila();
  if not interno.carro_ok(p_carro, p_visual) then return interno.erro('Carro inválido.'); end if;
  if exists (select 1 from interno.sala_jogadores where conta = c.id and codigo = cod) then
    update interno.sala_jogadores set carro = p_carro, visual = p_visual, visto = now(), pronto = true where conta = c.id;
    return interno.ver_sala(cod, c);
  end if;
  perform interno.arrumar(cod);
  select * into s from interno.salas where codigo = cod for update;
  if s.codigo is null then return interno.erro('Não achei essa sala.'); end if;
  if c.id = any (s.expulsos) and not c.admin then return interno.erro('Você foi retirado dessa sala.'); end if;
  select v into vaga from generate_series(0, 3) v where not exists (select 1 from interno.sala_jogadores where codigo = cod and lugar = v) order by v limit 1;
  if vaga is null then return interno.erro('A sala está cheia.'); end if;
  perform interno.largar(c.id);
  insert into interno.sala_jogadores (conta, codigo, lugar, carro, visual) values (c.id, cod, vaga, p_carro, p_visual);
  return interno.ver_sala(cod, c);
end $$;

-- Chamada a cada segundo e meio na sala e a cada 6 s na corrida: diz que o jogador continua ali e devolve a sala.
-- p_terminada é a última corrida que o aparelho já encerrou; assim um aviso atrasado não apaga uma largada nova.
create or replace function public.rally_sala(p_token text, p_terminada integer, p_carro text, p_visual text) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare c interno.contas := interno.quem(p_token); cod text;
begin
  if c.id is null then return interno.erro('sessao'); end if;
  perform interno.fila();
  update interno.sala_jogadores j set visto = now(), pronto = coalesce(p_terminada, 0) >= (select s.corrida from interno.salas s where s.codigo = j.codigo),
    carro = case when interno.carro_ok(p_carro, p_visual) then p_carro else carro end,
    visual = case when interno.carro_ok(p_carro, p_visual) then p_visual else visual end
  where conta = c.id returning codigo into cod;
  if cod is null then return interno.erro('fora'); end if;
  perform interno.arrumar(cod);
  return interno.ver_sala(cod, c);
end $$;

create or replace function public.rally_sair_sala(p_token text) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare c interno.contas := interno.quem(p_token);
begin
  if c.id is null then return interno.erro('sessao'); end if;
  perform interno.fila();
  perform interno.largar(c.id);
  return '{"ok":true}';
end $$;

-- Comandos do dono da sala e dos administradores. p_acao: mapa, modo, voltas, npcs, nivel, contato, publica, expulsar, fechar, correr.
create or replace function public.rally_mandar(p_token text, p_codigo text, p_acao text, p_valor text default null) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare c interno.contas := interno.quem(p_token); s interno.salas; alvo uuid; gente integer; soltos integer;
begin
  if c.id is null then return interno.erro('sessao'); end if;
  perform interno.fila();
  select * into s from interno.salas where codigo = upper(coalesce(p_codigo, '')) for update;
  if s.codigo is null then return interno.erro('Não achei essa sala.'); end if;
  if s.dono <> c.id and not c.admin then return interno.erro('Só o dono da sala pode fazer isso.'); end if;
  -- Os aparelhos leem os ajustes ao largar: com gente correndo, eles não mudam.
  if s.correndo and p_acao in ('mapa', 'modo', 'voltas', 'npcs', 'nivel', 'contato') then return interno.erro('Espere todos voltarem para a sala.'); end if;
  if p_acao = 'mapa' and interno.mapa_ok(p_valor) then update interno.salas set mapa = p_valor where codigo = s.codigo;
  elsif p_acao = 'modo' and p_valor in ('corrida', 'livre') then update interno.salas set modo = p_valor where codigo = s.codigo;
  elsif p_acao = 'voltas' and p_valor in ('0', '1', '2', '3', '5', '10') then update interno.salas set voltas = p_valor::smallint where codigo = s.codigo;
  elsif p_acao = 'npcs' and p_valor ~ '^[0-6]$' then update interno.salas set npcs = p_valor::smallint where codigo = s.codigo;
  elsif p_acao = 'nivel' and p_valor ~ '^[0-2]$' then update interno.salas set nivel = p_valor::smallint where codigo = s.codigo;
  elsif p_acao = 'contato' then update interno.salas set contato = p_valor = '1' where codigo = s.codigo;
  elsif p_acao = 'publica' then update interno.salas set publica = p_valor = '1' where codigo = s.codigo;
  elsif p_acao = 'fechar' then delete from interno.salas where codigo = s.codigo; return '{"ok":true}';
  elsif p_acao = 'expulsar' then
    select k.id into alvo from interno.sala_jogadores j join interno.contas k on k.id = j.conta
      where j.codigo = s.codigo and lower(k.gamertag) = lower(p_valor) and k.id <> c.id and (not k.admin or c.admin);
    if alvo is null then return interno.erro('Não dá para retirar esse jogador.'); end if;
    delete from interno.sala_jogadores where conta = alvo;
    -- A chave do canal muda, para quem saiu não continuar ouvindo. Durante a corrida ela fica.
    update interno.salas set expulsos = expulsos || alvo,
      chave = case when correndo then chave else encode(extensions.gen_random_bytes(12), 'hex') end where codigo = s.codigo;
    perform interno.arrumar(s.codigo);
  elsif p_acao = 'correr' then
    perform interno.arrumar(s.codigo);
    select count(*), count(*) filter (where not pronto) into gente, soltos from interno.sala_jogadores where codigo = s.codigo;
    if gente < 2 then return interno.erro('Precisa de pelo menos 2 jogadores.'); end if;
    if soltos > 0 then return interno.erro('Ainda tem gente correndo.'); end if;
    -- Canal novo a cada corrida: quem foi retirado não acompanha a próxima.
    update interno.salas set corrida = corrida + 1, correndo = true, chave = encode(extensions.gen_random_bytes(12), 'hex'), participantes = (select jsonb_agg(jsonb_build_object('lugar', j.lugar, 'gamertag', k.gamertag,
      'carro', j.carro, 'visual', j.visual) order by j.lugar) from interno.sala_jogadores j join interno.contas k on k.id = j.conta where j.codigo = s.codigo) where codigo = s.codigo;
    update interno.sala_jogadores set pronto = false where codigo = s.codigo;
  else return interno.erro('Comando desconhecido.');
  end if;
  return coalesce(interno.ver_sala(s.codigo, c), '{"ok":true}');
end $$;

-- ------------------------------------------------------------ permissões
do $$
declare f regprocedure;
begin
  for f in select p.oid::regprocedure from pg_proc p join pg_namespace n on n.oid = p.pronamespace
    where n.nspname = 'interno' or (n.nspname = 'public' and p.proname like 'rally\_%') loop
    execute format('revoke all on function %s from public, anon, authenticated', f);
  end loop;
  for f in select p.oid::regprocedure from pg_proc p join pg_namespace n on n.oid = p.pronamespace where n.nspname = 'public' and p.proname like 'rally\_%' loop
    execute format('grant execute on function %s to anon, authenticated', f);
  end loop;
end $$;
notify pgrst, 'reload schema';
