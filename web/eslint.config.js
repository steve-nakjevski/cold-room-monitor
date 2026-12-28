// @ts-check
const eslint = require('@eslint/js');
const { defineConfig } = require('eslint/config');
const tseslint = require('typescript-eslint');
const angular = require('angular-eslint');

const server = {
  group: ['@angular/common/http', '@angular/common/http/*', '@microsoft/signalr'],
  message: 'Use Backend. Only data/http-backend.ts talks to the server.',
};
const demo = {
  regex: '^(\\.\\./)+demo/',
  message: 'The app does not know the demo.',
};

module.exports = defineConfig([
  {
    files: ['**/*.ts'],
    extends: [
      eslint.configs.recommended,
      tseslint.configs.recommended,
      tseslint.configs.stylistic,
      angular.configs.tsRecommended,
    ],
    processor: angular.processInlineTemplates,
    rules: {
      '@angular-eslint/directive-selector': [
        'error',
        {
          type: 'attribute',
          prefix: 'app',
          style: 'camelCase',
        },
      ],
      '@angular-eslint/component-selector': [
        'error',
        {
          type: 'element',
          prefix: 'app',
          style: 'kebab-case',
        },
      ],
      'no-restricted-globals': [
        'error',
        { name: 'localStorage', message: 'The app keeps nothing in browser storage.' },
        { name: 'sessionStorage', message: 'The app keeps nothing in browser storage.' },
      ],
      'no-restricted-properties': [
        'error',
        {
          object: 'window',
          property: 'localStorage',
          message: 'The app keeps nothing in browser storage.',
        },
        {
          object: 'window',
          property: 'sessionStorage',
          message: 'The app keeps nothing in browser storage.',
        },
      ],
    },
  },
  {
    // The screens get their data from Backend. Only one file knows it is a server.
    files: ['**/*.ts'],
    ignores: ['src/app/data/http-backend.ts', 'src/app/data/http-backend.spec.ts'],
    rules: {
      'no-restricted-imports': ['error', { patterns: [server, demo] }],
    },
  },
  {
    files: ['**/*.html'],
    extends: [angular.configs.templateRecommended, angular.configs.templateAccessibility],
    rules: {},
  },
]);
