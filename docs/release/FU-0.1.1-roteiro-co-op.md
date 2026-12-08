# FU-0.1.1 — roteiro de teste co-op (host + convidado)

> **Natureza deste documento:** roteiro. Nada aqui foi observado em jogo e nada aqui
> publica. O que já está provado — 14/14 hooks ancorados no boot, build limpo contra a
> Assembly-CSharp 1.4.11 e inércia em single-player — **não** é re-testado aqui; este
> roteiro cobre só o que falta: o comportamento em co-op real, com dois jogadores.
>
> Instância de referência: `FollowUpMod` 0.1.1, GUID `com.gumatos.followupmod`.
> Espelho de estilo: `docs/release/FU-0.1.0.md`.

---

## 1. O que este roteiro precisa provar

| # | Pergunta | Evidência que fecha o caso |
|---|---|---|
| 1 | O personagem de nível baixo é promovido **antes** da comparação nativa dos dois níveis e **entra** na party? | ordem das linhas `gate` → `promoção provisória` → `entrada nativa confirmada`, e o tile fica selecionado |
| 2 | A janela de escolha (skills/itens/atributos) abre **depois** da entrada, não no seletor? | nenhuma janela de nível sobre a tela de escolha; primeiro `nivel: confirmar fase=Skills` só depois de `entrada nativa confirmada` |
| 3 | Depois do aceite o save **registra** o nível promovido, e o personagem volta com ele ao reabrir o jogo? | `ExperienceLevel` do arquivo do personagem em `18` (e a data de modificação mudou depois do aceite); ao reabrir, a ficha vem em nível 18 |
| 3b | Nada é gravado **antes** do aceite? | nenhum save com nível provisório: o seletor mostra nível 1 até a promoção aplicar, e uma seleção desfeita (§6) não deixa `18` no arquivo |
| 4 | Desmarcar o personagem antes de aceitar não deixa nada pendurado? | `seleção provisória revertida`, nenhuma janela de nível depois, nenhuma escolha devida |
| 5 | Host **sem** o mod não quebra o cliente com mod? | promoção acontece no cliente mesmo assim; log do host não tem nenhuma linha `FU:` |

Cada cenário abaixo tem **PASSA/FALHA** próprio. O release só anda com os cinco cenários
em PASSA (§8).

---

## 2. Pré-requisitos

- **Duas máquinas** (ou dois PCs na mesma rede), cada uma com **sua própria conta Steam**
  e sua cópia do jogo. Não vale abrir dois processos na mesma máquina com a mesma conta.
- **Os dois lados com FollowUpMod 0.1.1** (mesmo GUID, mesma versão). Para os cenários
  1–4 é obrigatório nos dois; o cenário 5 é justamente o host **sem** o mod.
- Em cada máquina, com o mod instalado, o log tem de começar com:
  `FollowUpMod 0.1.1 carregado. 14/14 patches;`
  e **sem** `falhas=` na mesma linha. Se a linha disser outra versão, pare: os dois lados
  precisam bater.
- Personagens de teste: no host, um personagem **nível 18** (personagem "âncora"); no
  convidado, um personagem **nível 1**. Nada de hardcore (esse caso não é coberto por
  este roteiro).
- Relógio: ~5 minutos por rodada, mais 2–3 por cenário.

### Antes de começar (baseline, 1 minuto)

1. **Feche o jogo** nos dois lados e apague (ou renomeie) `BepInEx/LogOutput.log` e
   `BepInEx/FollowUpMod.diag.log` — log velho é a causa mais comum de "PASSA" falso.
2. Anote o nível do personagem nível 1 **e** o arquivo dele:
   `%USERPROFILE%\AppData\LocalLow\Burst2Flame Entertainment\Stolen Realm\Character<N>.json`
   → campo `ExperienceLevel` (deve ser `1.0`) e a data de modificação do arquivo.
3. Anote a data de modificação de `GlobalSaveData.json` e de `ItemStash.json`.

O arquivo `Character<N>.json` é a única prova dura do cenário 3: é nele que o nível promovido tem
de aparecer depois do aceite. Anote o **número** do arquivo, porque é ele que você vai reabrir no
fim.

---

## 3. Cenário 1 — promoção antes da comparação, e entrada na party

**Objetivo:** o nível sobe dentro do clique, antes de o jogo comparar, e o personagem é
aceito.

1. Host: **Multiplayer → Roguelike → Host**, escolhe o personagem **nível 18** e confirma.
   - Observar: a party do host tem 1 membro; a porta do lobby está aberta para o convidado.
   - Procurar no log do host: `FU: lobby anunciado min=18 ok=True membros=1`.
     Se aparecer `ok=False`, o lobby não aceitou a chave — anote e siga, a promoção não
     depende disso (§5).
2. Convidado: entra no lobby pelo convite da Steam e cai na tela de escolha de personagem.
   - Observar: a tela de escolha abre **sem** nenhuma janela de subida de nível por cima.
   - Procurar no log do convidado: `FU: 14/14` já visto no boot e, no diag,
     `estado ToggleSelectedCharacter: hooks=` com `com.gumatos.followupmod` na lista de
     donos. Isso prova que o gancho está vivo **neste** processo.
3. Convidado: **clica no tile do personagem nível 1**.
   - Observar (na hora): o tile fica marcado; **nenhuma** janela de nível abre.
   - Procurar no log do convidado, **nesta ordem**:
     ```
     FU: clique tile=<Nome>/nivel 1 roster=True party=1 jaSel=True
     FU: gate nivel=1 ancora=18 minimo=18 promove=True delta=17
     FU: promoção provisória para nível 18 (17 níveis)
     ```
     A linha do tile pode já mostrar `nivel 18`: o clique é registrado depois do toggle,
     ou seja, **depois** da promoção — é o que se espera, não um erro.
   - No diag: `snapshot ancora=18 motivo=ok` antes das linhas de promoção.
4. Host: confirma a party (aceitar os personagens).
   - Observar: o personagem do convidado **entra** na party; nenhuma mensagem de recusa
     ("Cannot Add To Party" ou equivalente em PT-BR).
   - Procurar no log do convidado, depois das linhas do passo 3:
     ```
     FU-CICLO: entrada nativa confirmada; save liberado no nível 18
     ```
   - No log do host, o personagem agora aparece nível 18.

**PASSA** se: (a) as três linhas do passo 3 aparecem nessa ordem, com `promove=True` e
`delta=17`; (b) o personagem entra na party sem recusa; (c) `entrada nativa confirmada`
aparece **depois** da promoção; (d) não há `falhas=` no boot nem
`FU: gate indisponivel` no log.

**FALHA** se: o tile recusa o personagem mesmo com `promove=True`; a linha `gate` sai com
`promove=False`; ou `entrada nativa confirmada` aparece **antes** da promoção.

### Controle opcional (não conta para o PASSA)

Com a mesma dupla: saia da sessão, tire o `FollowUpMod.dll` do convidado, repita os
passos 1–4. O esperado é a **recusa nativa** (diferença de nível acima da tolerância de
±2). Depois recoloque a DLL. Serve para provar que a entrada do passo 4 é o mod, e não
sorte.

---

## 4. Cenário 2 — a escolha de nível abre depois da entrada

**Objetivo:** as recompensas nativas (skills → itens → atributos) são pedidas **fora** do
seletor de personagem.

1. Continuando do cenário 1 (personagem já aceito), aguarde o fim da tela de escolha e a
   preparação do mundo.
   - Observar: a janela de subida de nível abre **só agora** — nunca sobre a tela de
     escolha de personagem.
   - Procurar no diag do convidado, primeiro registro da fila:
     ```
     nivel: confirmar fase=Skills personagem=<Nome> fila=17
     ```
     `fila=17` é o número de níveis concedidos; se vier menor, houve teto (`ceiling_limited`)
     ou o personagem já tinha níveis não gastos — anote o valor.
2. Escolha uma skill e confirme.
   - Observar: a janela avança para **itens**, não para outra rodada de skills.
   - No diag: próxima linha `nivel: confirmar fase=Items`.
3. Escolha um item e confirme.
   - Observar: a janela vai para **atributos** (um bloco só).
   - No diag: `nivel: confirmar fase=Attributes`.
4. Distribua os pontos e confirme.
   - Observar: a janela fecha e não reabre 17 vezes.
   - No diag:
     ```
     nivel: atributos encerrados; entradas removidas=<N> restantes=0
     ```
5. Confira a ficha do personagem no jogo: nível 18, com as skills/itens/atributos
   escolhidos aplicados.

**PASSA** se: nenhuma janela de nível aparece durante a tela de escolha; a primeira
`confirmar fase=Skills` vem **depois** de `entrada nativa confirmada`; a ordem é
Skills → Items → Attributes; `restantes=0` no fim; ficha em nível 18.

**FALHA** se: a janela abrir no seletor, a ordem repetir skills por nível, ou a fila não
zerar (`restantes` > 0).

---

## 5. Cenário 3 — depois do aceite, o nível promovido fica no save

**Objetivo:** a promoção é definitiva para quem entrou. O save registra o nível novo como qualquer
progresso, e o personagem volta com ele na próxima sessão. Nada dela vaza **antes** do aceite.

1. Continuando do cenário 2 (personagem aceito, recompensas resolvidas), **encerre a sessão pelo
   caminho normal**: host volta ao menu principal (sair da partida). Não feche o processo com Alt+F4
   e não mate a tarefa — o save do personagem confirmado é liberado no aceite e gravado pelo jogo;
   sair à força pode cortar a gravação e invalidar o teste.
   - Procurar no log do convidado, no aceite (cenário 1/5):
     `FU-CICLO: entrada nativa confirmada; save liberado no nível 18`.
   - No diag: nenhuma linha de `seleção provisória revertida` para **este** personagem depois do
     aceite (a reversão só existe para seleção não aceita).
2. Volte ao menu e abra a ficha do personagem.
   - Observar: nível **18**, com as skills/itens/atributos daquela run aplicados, sem escolhas de
     nível pendentes.
3. Feche o jogo nos dois lados e reabra o arquivo `Character<N>.json` anotado no baseline.
   - Observar: `ExperienceLevel` em `18.0`.
   - Observar: a data de modificação do arquivo **mudou** desde o baseline, em algum momento
     posterior ao aceite.
4. Reabra o jogo no convidado e abra a ficha do personagem **sem** entrar em nenhuma sessão.
   - Observar: nível **18** persistido; não volta a 1.
5. `GlobalSaveData.json` e `ItemStash.json`: data de modificação pode ter mudado (o jogo grava
   normalmente); skills e itens da promoção devem aparecer atribuídos a esse personagem, dentro do
   save dele.

**PASSA** se: a ficha vem em 18 depois de reabrir o jogo **e** `ExperienceLevel` do arquivo é `18.0`
**e** a data de modificação mudou depois do aceite **e** existe a linha
`entrada nativa confirmada; save liberado no nível 18` antes da saída.

**FALHA** se: a promoção for gravada **antes** do aceite — nível provisório aparecendo no
`Character<N>.json` (ou no seletor) com o personagem ainda não aceito, ou `ExperienceLevel` em 18
depois de uma seleção desfeita (§6); se a ficha voltar em 1 ao reabrir o jogo; ou se aparecer
`FU: rollback não concluído; save provisório ainda protegido` (nesse caso **pare** e não deixe o
personagem ser usado até alguém olhar o save).

---

## 6. Cenário 4 — desmarcar antes de aceitar

**Objetivo:** seleção cancelada não deixa nível alto, nem escolha pendente, nem save sujo.

1. Nova sessão (host nível 18 já aceito). Convidado **clica** no personagem nível 1.
   - Observar: `FU: promoção provisória para nível 18` no log do convidado.
2. Convidado **clica de novo** no mesmo tile, desmarcando, **antes** do aceite do host.
   - Observar: o tile volta a ficar vazio; nenhuma janela de nível.
   - Procurar no diag: `FU-CICLO: seleção provisória revertida`.
3. Host aceita a party (sem esse personagem).
   - Observar: a party entra sem ele; nenhuma janela de nível abre para ele depois.
4. Convidado confere a ficha: nível **1**.
5. Repita 1–4 uma vez, agora desmarcando pelo **cancelar/voltar** da tela de escolha em
   vez do segundo clique.
   - Esperado: o mesmo `seleção provisória revertida`, sem linha de erro.

**PASSA** se: em ambos os caminhos o nível volta a 1, o diag tem
`seleção provisória revertida`, e **não** aparece `entrada nativa confirmada` para esse
personagem nem depois `confirmar fase=`.

**FALHA** se: o personagem continuar em 18 na ficha, aparecer janela de nível para ele, ou
o diag só mostrar `EXCECAO no gate` / `pré-seleção indisponível`.

---

## 7. Cenário 5 — host **sem** o mod (modo cliente)

**Objetivo:** um host vanilla não impede o cliente com mod de ajustar, e não quebra nada.

1. Host: remova/desative o FollowUpMod (perfil do r2modman sem o mod) e reinicie o jogo.
   Confirme no `LogOutput.log` do host que **não** existe nenhuma linha `FollowUpMod`.
2. Host: Multiplayer → Roguelike → Host, personagem nível 18 confirmado.
3. Convidado (com o mod): entra, clica no personagem nível 1.
   - Observar: mesmo comportamento do cenário 1.
   - Procurar no log do convidado:
     ```
     FU: gate nivel=1 ancora=18 minimo=18 promove=True delta=17
     FU: promoção provisória para nível 18 (17 níveis)
     ```
     e, no aceite, `FU-CICLO: entrada nativa confirmada; save liberado no nível 18`.
   - Procurar no log do **host**: nenhuma linha `FU:`. Isso é o esperado — o anúncio no
     lobby (`FU: lobby anunciado ...`) só existe no host **com** o mod.
4. Confirme que o personagem entra e que a janela de nível abre depois da entrada (como no
   cenário 2, em versão curta: só observe que ela não abre no seletor).

**PASSA** se: o cliente promove e entra normalmente; o host vanilla não mostra erro,
desconexão ou recusa; o log do host continua sem `FU:`.

**FALHA** se: o cliente não promover sem o host ter o mod (a promoção é local e não pode
depender do anúncio), ou a sessão cair/desincronizar.

---

## 8. Checklist de publicação

Só depois dos cinco cenários em PASSA. Este checklist **não** publica nada; ele diz se o
pacote pode ser publicado.

- [ ] **Cinco PASSA Registrados** — cenários 1 a 5 com o `LogOutput.log` e o
      `FollowUpMod.diag.log` das duas máquinas anexados ao cartão de release (arquivos, não
      trechos copiados à mão).
- [ ] **Save do cenário 3 com o nível promovido** — cópia do `Character<N>.json` com
      `ExperienceLevel` `18.0` e data de modificação posterior ao aceite, mais a ficha em 18
      depois de reabrir o jogo. É a prova de que a promoção persiste e de que nada foi gravado
      antes do aceite.
- [ ] **Boot limpo nos dois lados** — `FollowUpMod 0.1.1 carregado. 14/14 patches;` sem
      `falhas=`, e nenhum `ALVO AUSENTE` / `FALHOU` no diag.
- [ ] **Sem `FU: inerte (not_multiplayer)`** em log de sessão co-op — essa string é da
      0.1.0; se aparecer, a DLL em jogo não é a 0.1.1 e o teste inteiro é inválido.
- [ ] **Versão única nos quatro espelhos** — `FollowUpMod.csproj` (`0.1.1`),
      `Plugin.cs` (`const Version`), `manifest.json` (`version_number`) e `README.md`.
- [ ] **Zip da 0.1.1 empacotado a partir desta DLL** — hoje `dist/` só tem
      `gumatos-FollowUpMod-0.1.0.zip`; o pacote de 0.1.1 ainda precisa ser gerado e a DLL
      de dentro dele conferida (sha256 igual ao build).
- [ ] **Texto do README atualizado com o que foi observado** — a seção "Ainda não
      verificado em jogo" lista justamente os caminhos destes cenários; ela só pode
      encolher com evidência de log.
- [ ] **Entrada no ledger** `release/mods.json` e passo de upload no workflow — decisão do
      dono; sem isso o pipeline nunca envia (ver `FU-0.1.0.md` §7).
- [ ] **Nada de `ceiling_limited`** nos logs de PASSA (com teto global 30 e party
      Roguelike em 20, esse ramo não deve aparecer).

---

## 9. O que NÃO fazer

- **Não alterar o save** — nada de editar `Character<N>.json`, restaurar `.backup`, apagar
  personagem ou "consertar" nível à mão durante o teste. Se o cenário 3 falhar, o arquivo é
  a evidência: copie, não corrija.
- **Não usar a mesma conta Steam em dois processos** (duas janelas, sandbox, segundo PC
  logado na mesma conta). O lobby e o save se misturam e o resultado não vale.
- **Não publicar nada antes do PASSA** — sem upload na Thunderstore, sem Release, sem
  `git push`, sem dispatch de workflow. Publicar com um cenário em FALHA queima a versão.
- **Não trocar a DLL nem a versão no meio da rodada** — os dois lados têm de estar em
  0.1.1 do começo ao fim; versão diferente não gera aviso no log.
- **Não fechar o jogo à força** no cenário 3 (Alt+F4, matar processo): o rollback roda no
  caminho normal de saída; fechar à força testa outra coisa, que não é esta.
- **Não testar com personagem hardcore** — o portão não olha a flag Hardcore e esse caso
  nunca foi exercitado; ele não é coberto por nenhum PASSA deste roteiro.
- **Não usar log antigo** como evidência: apague os dois logs antes de cada rodada, senão a
  linha que você procura pode ser de uma sessão anterior.
- **Não contar o controle opcional do §3 como PASSA** — ele é ilustrativo; o critério é o
  dos cinco cenários.
