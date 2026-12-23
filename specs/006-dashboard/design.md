# Referência visual: Horizon UI (versão Tailwind/Next.js, licença MIT)

Origem local: `C:\Users\alyso\Downloads\horizon-next-v1.0.0` (não faz parte do repositório).

## Como aproveitar

Reproduzir o visual no frontend atual (React + Vite + CSS Modules). **Não** trazer Next.js, Tailwind,
Chakra, ApexCharts, react-icons nem outras dependências do template (constituição, princípio VII e
restrições de stack). Se algum trecho ou arquivo for copiado, manter o aviso de copyright MIT do
Horizon UI. A marca continua sendo UptimeX: sem logo, nome, imagens ou cartões promocionais do template.

## Tokens (destino: `frontend/src/styles/tokens.css`)

| Uso | Valor |
| --- | --- |
| Fundo da aplicação | `#F4F7FE` |
| Superfície (cartões, menu lateral) | `#FFFFFF` |
| Texto principal / títulos | `#1B254B` |
| Texto secundário | `#A3AED0` (só decorativo; para texto pequeno usar `#707EAE`, contraste melhor) |
| Primária | `#422AFB` (hover `#3311DB`) |
| Sucesso / alerta / erro | `#01B574` / `#FFB547` / `#E31A1A` |
| Raio dos cartões | 20px |
| Sombra dos cartões | `14px 17px 40px 4px rgba(112, 144, 176, 0.08)` |
| Fonte | DM Sans (`public/fonts/dm-sans`, licença OFL; levar o `OFL.txt` junto) |

## Estrutura

- **Menu lateral** fixo (~300px), branco, com marca no topo, divisor e itens com ícone; item ativo em
  destaque com barra vertical primária à direita. Abaixo de 1200px vira gaveta aberta por botão.
- **Barra superior** translúcida com desfoque: caminho da página e, à direita, o usuário
  e "Sair" (o título grande fica na própria página).
- **Conteúdo** em grade com espaçamento de 20px.

## Arquivos do template a consultar

- `tailwind.config.js` (cores)
- `src/app/admin/layout.tsx`, `src/components/sidebar/`, `src/components/navbar/`
- `src/components/card/index.tsx`, `src/components/widget/Widget.tsx`
- `src/app/admin/default/page.tsx` (composição do dashboard)

## Composição do dashboard

1. Cartões de indicador (ícone em círculo claro, rótulo pequeno, valor grande): total, online,
   offline, disponibilidade, tempo médio, incidentes ativos.
2. Duas colunas: incidentes ativos e últimas verificações, em cartões com tabela.
3. Uma coluna em telas pequenas.

Os gráficos do template não entram: séries temporais estão fora do escopo da spec.
