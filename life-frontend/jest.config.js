module.exports = {
  testTimeout: 20000,
  // Sin esta lista la cobertura solo cuenta los archivos que alguna prueba importa. Los patrones no
  // llevan la carpeta porque cada proyecto los resuelve contra su propia raíz.
  collectCoverageFrom: [
    '**/*.{ts,tsx}',
    '!**/*.d.ts',
    '!**/*.test.{ts,tsx}',
    '!**/*.config.ts',
    '!**/jest.setup.ts',
    '!**/testing/**',
    '!**/node_modules/**',
    '!**/dist/**',
    '!**/.expo/**',
    '!**/src-tauri/**',
  ],
  projects: [
    '<rootDir>/apps/mobile',
    '<rootDir>/apps/web',
    '<rootDir>/apps/desktop',
    '<rootDir>/packages',
    '<rootDir>/packages/ui',
  ],
};
