# MB FLOW Finance

Aplicação financeira local para o grupo MB FLOW. O escopo atual mantém um perfil administrador e banco SQLite; PostgreSQL fica para uma etapa futura.

## Executar localmente

Requisitos: .NET SDK 10.0.301 ou patch compatível da linha 10.0 e Node.js/npm. O `global.json` fixa a seleção do SDK usada no ambiente de desenvolvimento.

Terminal 1, na raiz do projeto:

```powershell
Copy-Item src/FlowFinance.Api/appsettings.Development.example.json src/FlowFinance.Api/appsettings.Development.json
# Edite o novo arquivo e defina uma chave JWT e uma senha local fortes.
dotnet run --project src/FlowFinance.Api --configuration Release
```

Terminal 2:

```powershell
cd src/FlowFinance.Web
npm install
npm run dev
```

Abra `http://127.0.0.1:5173` e entre com o administrador configurado no seu `appsettings.Development.json`. Esse arquivo é local e não entra no Git.

O SQLite é criado em `src/FlowFinance.Api/flowfinance.db`. As migrations são aplicadas ao iniciar a API.

## Funcionalidades disponíveis

- Login local com perfil administrador.
- Listagem, criação e edição de empresas.
- Cadastro e edição de clientes e fornecedores, incluindo ativação/inativação.
- Receitas por empresa e cliente, com competência, emissão, previsão de recebimento, retenções e histórico de recebimentos parciais.
- Despesas por empresa, categoria e fornecedor opcional, com vencimento e histórico de pagamentos parciais.
- Fechamentos financeiros independentes por cliente, contrato e competência: geração idempotente, entrada de horas/valores variáveis, memória de cálculo, pendências, recebimentos parciais, confirmação, conclusão e reabertura auditáveis.
- Cadastro de contratos com empresa recebedora, cliente, vigência, status e regra de recebimento; linhas fixas, por hora ou variáveis; beneficiários e regras de distribuição versionadas. Fórmulas usam operações permitidas e parâmetros configuráveis.
- Distribuições por beneficiário, com ajustes justificados, datas de pagamento, pagamentos parciais e snapshots das regras e bases usadas.
- Despesas vinculadas a um ciclo ou compartilhadas entre ciclos por percentual ou valor. O total rateado não pode superar o valor da despesa; o valor alocado reduz a sobra do ciclo.
- Política de caixa por empresa para definir a competência inicial de geração e se a sobra concluída é carregada ao mês seguinte (padrão: não).
- Fluxo de caixa cronológico com eventos identificados, saldo diário/acumulado, visões de realizado, previsto e consolidado, além de entradas, saídas disponíveis e compromissos pendentes. O livro lê cada fonte financeira original uma única vez; projeções não são recebimentos.
- Profissionais com regras de remuneração versionadas por vigência e separadas do preço faturado ao cliente.
- Fechamento mensal de profissionais legado, mantido separado dos novos ciclos; pagamentos históricos aguardam revisão individual antes de entrar no caixa.
- Revisão de pagamentos profissionais antigos: a inclusão exige empresa e justificativa; uma despesa de mesmo valor e data pode ser associada manualmente e é omitida do caixa para evitar dupla contagem. Pagamentos excluídos não entram no caixa; pendentes não alteram saldos.
- Importação revisável de NFS-e em PDF, com extração de texto no navegador e confirmação explícita antes de registrar uma receita.
- PWA responsivo, instalável em navegadores compatíveis, com shell disponível offline. Operações financeiras continuam exigindo conexão; a API não é armazenada em cache nem recebe gravações offline.

O filtro mensal de receitas e despesas usa a competência. O fluxo de caixa agrupa lançamentos realizados pela data efetiva de recebimento/pagamento e saldos pendentes pela data prevista/vencimento.

### Profissionais e fechamentos

Em ambiente de desenvolvimento, os dados iniciais incluem Wendell Barros, Layon Sales e Junior. Os valores informados para Wendell e Layon são cadastrados como regras iniciais. A taxa horária de Junior não foi presumida: configure-a antes de incluir horas no fechamento. Datas de vigência e condições de pagamento devem ser conferidas com os contratos reais.

O cálculo do 5º dia útil considera fins de semana e feriados nacionais/bancários móveis e fixos; feriados estaduais e municipais não são configurados.

Na tela **Pagamentos antigos**, selecione o mês pela data efetiva e revise cada pagamento profissional legado. Para incluir um pagamento no caixa, informe a empresa e uma justificativa. Uma despesa é sugerida somente quando tem o mesmo valor e a mesma data; associá-la inclui o pagamento profissional uma única vez e omite a despesa duplicada do fluxo. Sem correspondência, o pagamento pode ser incluído sem vínculo, desde que a empresa seja escolhida. A decisão de excluir mantém a despesa original no caixa, se houver.

### Ciclos financeiros por contrato

O seed de desenvolvimento cria Performait (5º dia útil), Cetrel (dia 15) e Opilium (último dia do mês), além das linhas e regras parametrizadas. A competência de transição da Performait é configurada em `FinancialSeed:PerformaitTransitionCompetence` no `appsettings.Development.json`; o valor inicial confirmado é `2026-12-01`. Até a competência anterior, Junior (R$ 900) e João (R$ 3.700) permanecem vigentes; a partir da transição, Layon (R$ 900) e Everton (R$ 2.000) substituem essas regras.

#### Sincronizar os dados-base na homologação

O seed financeiro também pode ser executado na homologação, de forma idempotente, para criar empresas, clientes, contratos, linhas, beneficiários e regras que ainda não existirem. No ambiente da aplicação, configure temporariamente:

```text
FinancialSeed__Enabled=true
FinancialSeed__PerformaitTransitionCompetence=2026-12-01
```

Reinicie a aplicação para aplicar migrations e o seed. Depois de confirmar que os fechamentos estão disponíveis, remova ou defina `FinancialSeed__Enabled=false` e reinicie novamente. O seed não é uma cópia integral do SQLite local: ele cria apenas o conjunto-base versionado no código e não sobrescreve alterações já existentes.

Os lançamentos e fórmulas financeiros do seed são somente dados de desenvolvimento e devem ser conferidos antes de uso real. O Wendell informado pelo administrador é cadastrado como despesa de referência de R$ 900 no mês de transição (R$ 800 + R$ 100 de auxílio, 80 horas), com pagamento pelo ciclo Cetrel; o contador de R$ 400 também é criado como despesa de referência. Essas despesas precisam ser vinculadas/rateadas ao ciclo na tela e criadas para cada competência futura. A regra isolada de Wendell da planilha não é importada automaticamente.

Na tela **Contratos e regras**, cadastre contratos, linhas faturáveis, beneficiários e fórmulas de distribuição. Alterações comerciais devem receber a vigência correta; regras usadas em ciclos concluídos permanecem preservadas. Na tela **Fechamentos por cliente**, escolha a competência e empresa e gere os ciclos dos contratos ativos. O detalhe permite informar horas ou valores variáveis, registrar recebimentos, consultar fórmulas/bases e histórico, ajustar distribuições com justificativa, lançar pagamentos, vincular despesas e confirmar/concluir/reabrir o ciclo. A política de caixa pode ser alterada para cada empresa a partir da lista de fechamentos.

Para chamadas manuais, consulte `src/FlowFinance.Api/FinancialCycles.http`. O OpenAPI da API fica em `/openapi/v1.json` no ambiente de desenvolvimento.

### Importação de NFS-e

O PDF é armazenado no SQLite local. A extração é feita no navegador; o usuário deve revisar os campos e confirmar a receita manualmente. PDFs digitalizados sem texto selecionável não recebem OCR e devem ser preenchidos/revisados manualmente. O limite de upload é 10 MB e 50 páginas.

### PWA

O service worker é registrado apenas no build de produção. Para testar instalação e uso do shell offline, sirva o conteúdo de `src/FlowFinance.Web/dist` por HTTPS ou em `localhost`, com a API disponível para operações financeiras. A interface preserva o formulário atual durante uma queda de conexão, mas não persiste rascunhos depois de recarregar ou fechar a página.

## Persistência e desenvolvimento

As alterações do banco são aplicadas por migrations no início da API. Para validar o frontend, API e testes:

```powershell
dotnet build FlowFinance.slnx --configuration Release
dotnet test tests/FlowFinance.Api.Tests/FlowFinance.Api.Tests.csproj --configuration Release
cd src/FlowFinance.Web
npm run build
```

O SQLite principal fica em `src/FlowFinance.Api/flowfinance.db`; não remova esse arquivo se quiser preservar os dados locais.

## Primeiro acesso

- Uma conta nova recebe uma senha inicial pela configuração do ambiente, fora do Git.
- O primeiro login com essa senha mostra a tela de troca e não emite token de acesso.
- Escolha uma senha diferente, com pelo menos 16 caracteres e até 72 bytes. Após salvar, a senha inicial deixa de funcionar.
- A migration não obriga contas já existentes a trocar a senha. Ela preserva os logins atuais.
- SQLite e SQL Server têm migrations separadas, aplicadas pelo backend ao iniciar.
