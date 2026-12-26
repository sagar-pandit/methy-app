const path = require('path');

const root = process.cwd();
const angularAppDir = path.join(root, 'frontend', 'methi-app');
const eslintBin = path.join(angularAppDir, 'node_modules', 'eslint', 'bin', 'eslint.js');
const eslintConfig = path.join(angularAppDir, 'eslint.config.js');

// dotnet format --include expects relative paths from the repo root.
// Auto-fix formatting in place (no --verify-no-changes) so the commit
// always contains properly formatted code.
const dotnetFormat = (project) => (files) => {
  const includes = files
    .map((f) => `--include "${path.relative(root, f).replace(/\\/g, '/')}"`)
    .join(' ');
  return `dotnet format ${project} ${includes}`;
};

module.exports = {
  // The E2E project is not part of Methi.slnx, so it needs its own command.
  'backend/**/*.cs': dotnetFormat('backend/Methi.slnx'),
  'e2e/**/*.cs': dotnetFormat('e2e/Methi.E2E.csproj'),

  // Run ESLint and Prettier only on files inside the Angular app.
  // ESLint is installed inside the Angular app; pass --config explicitly so
  // ESLint finds the config regardless of cwd.
  'frontend/methi-app/**/*.{ts,html,scss}': (files) => {
    const fileArgs = files.map((f) => `"${f}"`).join(' ');
    return [
      `node "${eslintBin}" --config "${eslintConfig}" --fix ${fileArgs}`,
      `npx prettier --write ${fileArgs}`,
    ];
  },

  '*.{js,json,md,yml,yaml}': 'prettier --write',
};
