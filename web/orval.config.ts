import { defineConfig } from 'orval'

/**
 * The API client is generated from the backend's OpenAPI document: `yarn api:gen` with the API running
 * (docker compose app on :8080, or `dotnet run` on :5180 with API_URL=http://localhost:5180).
 * src/api/endpoints and src/api/models are generated - never edit them by hand; they are rewritten every time.
 */
const api = process.env.API_URL ?? 'http://localhost:8080'

export default defineConfig({
  sddwiki: {
    input: { target: `${api}/openapi/v1.json` },
    output: {
      mode: 'tags-split',
      target: 'src/api/endpoints',
      schemas: 'src/api/models',
      // TanStack Query hooks (useGetSpaces, useSavePage...) over our fetch mutator, no axios
      client: 'react-query',
      httpClient: 'fetch',
      clean: true,
      prettier: false,
      override: {
        // the session cookie, problem+json errors as ApiError, and the plain body as the result
        mutator: { path: 'src/api/mutator.ts', name: 'apiFetch' },
        fetch: { includeHttpResponseReturnType: false },
        query: { signal: true },
      },
    },
  },
})
