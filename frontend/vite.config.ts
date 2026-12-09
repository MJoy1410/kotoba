import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'
import { readFileSync } from 'node:fs'

// https://vite.dev/config/
export default defineConfig(({ command, isPreview }) => ({
  plugins: [
    react(),
    {
      name: 'kotoba-oauth-dev-check',
      apply: 'serve',
      configureServer(server) {
        server.middlewares.use((request, response, next) => {
          const path = request.url?.split('?')[0]
          if (path !== '/__oauth-check') return next()
          response.setHeader('Content-Type', 'text/html; charset=utf-8')
          response.setHeader('Cache-Control', 'no-store')
          response.setHeader('Referrer-Policy', 'no-referrer')
          const api =
            process.env.KOTOBA_OAUTH_TEST_API ?? 'https://localhost:7041'
          if (!/^https:\/\/localhost:\d+$/.test(api))
            throw new Error(
              'OAuth dev API must be HTTPS localhost with an explicit port',
            )
          response.end(
            readFileSync(
              new URL('./tests/google-oauth-check.html', import.meta.url),
              'utf8',
            ).replace(
              "const api = 'https://localhost:7041';",
              `const api = ${JSON.stringify(api)};`,
            ),
          )
        })
      },
    },
  ],
  server: {
    https:
      command === 'serve' && !isPreview
        ? {
            cert: readFileSync(
              new URL('./.certs/localhost.pem', import.meta.url),
            ),
            key: readFileSync(
              new URL('./.certs/localhost.key', import.meta.url),
            ),
          }
        : undefined,
    host: 'localhost',
    port: 5173,
    strictPort: true,
  },
}))
