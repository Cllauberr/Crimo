import js from '@eslint/js'
import reactHooks from 'eslint-plugin-react-hooks'
import globals from 'globals'
import tseslint from 'typescript-eslint'

export default tseslint.config(
  { ignores: ['dist'] },
  js.configs.recommended,
  tseslint.configs.recommended,
  reactHooks.configs.flat.recommended,
  { languageOptions: { globals: globals.browser } },
  { files: ['scripts/**'], languageOptions: { globals: globals.node } },
  {
    files: ['src/**/*.{ts,tsx}'],
    // Os testes repetem os valores de propósito: assim acusam uma troca por engano.
    ignores: ['src/**/*.test.{ts,tsx}', 'src/paths.ts'],
    rules: {
      'no-restricted-syntax': [
        'error',
        {
          selector:
            ':matches(Property[key.name="queryKey"], CallExpression[callee.property.name=/^[gs]etQueryData$/]) > ArrayExpression > Literal:first-child',
          message: 'Use a chave exportada por quem faz a consulta, como `dayKey`.',
        },
        {
          // Rota da API também começa com "/", mas o tipo do contrato já a confere.
          selector:
            ':matches(Literal[value=/^(\\u002F(?!api\\u002F)|#)/], TemplateElement:first-child[value.raw=/^(\\u002F(?!api\\u002F)|#)/])',
          message: 'Endereço de página e âncora vêm de `src/paths.ts`.',
        },
      ],
    },
  },
)
