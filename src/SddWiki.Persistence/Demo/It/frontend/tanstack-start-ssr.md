---
title: React + TanStack Start (SSR) starter
summary: How we start a new server-rendered React front end with TanStack Start - layout, routing, loaders, SSR and hydration, environment variables, build and Docker image.
tags: [frontend, react, tanstack, ssr]
---

New web front ends that need server rendering (public pages, SEO, fast first paint) start on
**TanStack Start**: React with TanStack Router, server functions and SSR, built with Vite. Internal tools that live
behind a login can stay a plain Vite single-page app.

## Create the project

```bash
npx @tanstack/cli create orders-web
cd orders-web
npm run dev
```

The CLI asks for add-ons (TanStack Query, Tailwind, auth…); take only what the project needs today. Commit the
generated project before you change anything, so the first diff shows your work only.

## Layout

```text
orders-web/
├── vite.config.ts
├── src/
│   ├── router.tsx          creates the router (one per request on the server)
│   ├── routeTree.gen.ts    generated from src/routes - do not edit, commit it
│   ├── routes/
│   │   ├── __root.tsx      the HTML document: <head>, <body>, scripts
│   │   ├── index.tsx       /
│   │   └── orders.$id.tsx  /orders/:id
│   └── server/
│       └── orders.ts       server functions (run only on the server)
└── package.json
```

## Vite configuration

```ts
// vite.config.ts
import { defineConfig } from 'vite'
import { tanstackStart } from '@tanstack/react-start/plugin/vite'
import { nitro } from 'nitro/vite'
import viteReact from '@vitejs/plugin-react'

export default defineConfig({
  server: { port: 3000 },
  // the React plugin must come after the Start plugin
  plugins: [tanstackStart(), nitro(), viteReact()],
})
```

The `nitro` plugin builds the production server; without it there is nothing to run in a container.

## Router and the root route

```tsx
// src/router.tsx
import { createRouter } from '@tanstack/react-router'
import { routeTree } from './routeTree.gen'

// a new router for every request - never share one between users on the server
export function getRouter() {
  return createRouter({ routeTree, scrollRestoration: true })
}
```

```tsx
// src/routes/__root.tsx
import { Outlet, createRootRoute, HeadContent, Scripts } from '@tanstack/react-router'

export const Route = createRootRoute({
  head: () => ({
    meta: [
      { charSet: 'utf-8' },
      { name: 'viewport', content: 'width=device-width, initial-scale=1' },
      { title: 'Orders' },
    ],
  }),
  component: () => (
    <html lang="en">
      <head>
        <HeadContent />
      </head>
      <body>
        <Outlet />
        <Scripts />
      </body>
    </html>
  ),
})
```

## Loading data: loaders and server functions

A route's `loader` runs **on the server for the first request** and in the browser for later navigation. Code that
needs secrets or the database goes into a **server function**, which always runs on the server - the browser calls
it over HTTP.

```ts
// src/server/orders.ts
import { createServerFn } from '@tanstack/react-start'

export const getOrder = createServerFn({ method: 'GET' })
  .validator((data: { id: string }) => data)
  .handler(async ({ data }) => {
    // process.env is safe here: this never reaches the browser
    const response = await fetch(`${process.env.ORDERS_API_URL}/api/orders/${data.id}`)
    if (!response.ok) throw new Error(`Order ${data.id}: ${response.status}`)
    return (await response.json()) as { id: string; customer: string; total: number }
  })
```

```tsx
// src/routes/orders.$id.tsx
import { createFileRoute } from '@tanstack/react-router'
import { getOrder } from '../server/orders'

export const Route = createFileRoute('/orders/$id')({
  loader: ({ params }) => getOrder({ data: { id: params.id } }),
  component: OrderPage,
})

function OrderPage() {
  const order = Route.useLoaderData()
  return <h1>Order {order.id} for {order.customer}</h1>
}
```

## SSR and hydration in two sentences

On the first request the server runs the loaders, renders the HTML and sends it together with the loader data, so
the page is readable before any JavaScript runs. The browser then **hydrates**: React attaches to the existing HTML
using the same data, without fetching it again - from then on navigation happens in the browser.

Rules that follow from it:

- **Render the same thing on both sides.** `Date.now()`, `Math.random()` or `window` in a component's render give different HTML in the browser and a hydration warning. Read browser-only values in `useEffect`.
- **Routes that cannot render on the server** (heavy charts, browser APIs) can opt out per route with `ssr: false`, or `ssr: 'data-only'` to load data on the server but render in the browser.

## Environment variables

| Where | Prefix | Read with | Example |
|---|---|---|---|
| Server only (server functions) | none | `process.env.NAME` | `ORDERS_API_URL`, `SESSION_SECRET` |
| Also in the browser | `VITE_` | `import.meta.env.VITE_NAME` | `VITE_APP_NAME` |

- `VITE_` variables are **baked into the JavaScript at build time** and visible to anyone - never put a secret there.
- Server variables are read at run time, so the same image works in every environment.

## Build and run

```json
{
  "scripts": {
    "dev": "vite dev",
    "build": "vite build",
    "start": "node .output/server/index.mjs"
  }
}
```

`npm run build` writes the server and the browser files to `.output/`; `npm start` runs the server on port 3000
(`PORT` changes it).

## Docker image

```dockerfile
FROM node:24-slim AS build
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci
COPY . .
RUN npm run build

FROM node:24-slim
WORKDIR /app
ENV NODE_ENV=production PORT=3000
COPY --from=build /app/.output ./.output
USER node
EXPOSE 3000
CMD ["node", ".output/server/index.mjs"]
```

- The runtime image holds only `.output` - the build bundles what the server needs, no `node_modules` copy.
- `CMD` starts `node` directly so the server gets `SIGTERM`. Resources, probes and shutdown for this image are on the [Node.js pod example](../kubernetes/pod-examples/nodejs.md).
