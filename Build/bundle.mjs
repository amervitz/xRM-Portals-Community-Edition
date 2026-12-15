// Builds the portal's script and stylesheet bundles into Samples/MasterPortal/dist/ and writes
// bin/ClientBundles.json, which App_Start/BundlePaths.cs reads to render the bundle URLs.
// MSBuild runs this from Build/ClientBundles.targets when a bundle input has changed.

import { createHash } from 'node:crypto';
import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import CleanCSS from 'clean-css';
import { minify } from 'terser';
import moment from '../Samples/MasterPortal/js/moment-with-locales.min.js';

// Paths below are relative to the portal project.
process.chdir(fileURLToPath(new URL('../Samples/MasterPortal/', import.meta.url)));

const dist = 'dist/';
const obj = 'obj/ClientBundles/';
const manifestPath = 'bin/ClientBundles.json';

// The preform and timeago bundle names include the installed Moment version.
const momentTag = 'moment_' + moment.version.replaceAll('.', '_');

// ---------------------------------------------------------------------------------------------------------------------
// Bundle contents, in load order
// ---------------------------------------------------------------------------------------------------------------------

const preform = [
  'js/jquery-1.12.4.min.js',
  'js/jquery-migrate-1.4.1.min.js',
  'js/respond.min.js',
  'js/underscore-min.js',
  'js/moment-with-locales.min.js',
  'js/DateFormat.js',
  'js/URI.min.js',
  'js/bootstrap-datetimepicker.min.js',
  'js/jquery-ui.min.js',
  'js/ckeditor-basepath.js',
  'js/ckeditor/ckeditor.js',
  'js/antiforgerytoken.js',
  'js/ckoverwriteclass.js',
];

const postpreform = [
  'js/eventListener.polyfill.js',
  'js/handlebars.js',
  'js/date.js',
  'js/timeago/jquery.timeago.js',
  'js/google-code-prettify/prettify.js',
  'js/jquery.cookie.js',
  'js/jquery.bootstrap-pagination.js',
  'js/jquery.blockUI.js',
  'js/jquery.form.min.js',
];

// Highcharts is optional and only included when its files are present.
const highcharts = [
  'js/charts/highcharts/highcharts.js',
  'js/charts/highcharts/funnel.js',
].filter(existsSync);

const app = [
  'js/entity-notes.js',
  'js/entity-form.js',
  'js/entity-grid.js',
  'js/entity-associate.js',
  'js/entity-lookup.js',
  'js/quickform.js',
  'js/serialized-query.js',
  'Areas/Cms/js/ads.js',
  'Areas/Cms/js/polls.js',
  'Areas/Chat/js/auth.js',
  'Areas/CaseManagement/js/case-deflection.js',
  'Areas/CaseManagement/js/entitlements.js',
  'Areas/Search/js/faceted-search.js',
  'Areas/KnowledgeManagement/js/article.js',
  'js/badges.js',
  'js/sharepoint-grid.js',
  ...highcharts,
  'js/charts/crm/MicrosoftAjax.js',
  'js/charts/crm/Microsoft.Crm.Client.Core.js',
  'js/charts/crm/CrmInternalUtility.js',
  'js/charts/crm/CrmHighchartsLibrary.js',
  'js/charts/crm/PortalChartOrchestrator.js',
  'js/charts/chart.js',
  'js/jQuery.rateit.min.js',
  'js/rating.js',
  'js/portal.js',
];

const styles = [
  'js/google-code-prettify/prettify.css',
  'css/bootstrap-datetimepicker.min.css',
  'css/rateit.css',
  'css/portal.css',
  'css/timeline.css',
  'css/comments.css',
  'css/map.css',
  'css/webforms.css',
  'css/ckmenu.css',
  'css/jquery-ui.min.css',
  'Areas/Search/css/facet.css',
  'Areas/Search/css/search-content.css',
];

// CRM language IDs select the timeago translation, including legacy Serbian IDs.
const locales = {
  1025: 'ar', 1026: 'bg', 1027: 'ca', 1028: 'zh-TW', 1029: 'cs', 1030: 'da',
  1031: 'de', 1032: 'el', 1033: 'en', 1034: 'es', 1035: 'fi', 1036: 'fr',
  1037: 'he', 1038: 'hu', 1040: 'it', 1041: 'ja', 1042: 'ko', 1043: 'nl',
  1044: 'no', 1045: 'pl', 1046: 'pt-br', 1048: 'ro', 1049: 'ru', 1050: 'hr',
  1051: 'sk', 1053: 'sv', 1054: 'th', 1055: 'tr', 1057: 'id', 1058: 'uk',
  1060: 'sl', 1061: 'et', 1062: 'lv', 1063: 'lt', 1066: 'vi', 1069: 'eu',
  1081: 'hi', 1086: 'ms', 1087: 'kk', 1088: 'ky', 1110: 'gl', 2052: 'zh-CN',
  2070: 'pt', 2074: 'rs', 3076: 'zh-HK', 3082: 'es', 3098: 'sr',
  9242: 'sr-Latn', 10266: 'sr',
};

// Files copied into a bundle without minifying.
const unminified = new Set(['js/ckeditor/ckeditor.js']);

// ---------------------------------------------------------------------------------------------------------------------
// Minifying
// ---------------------------------------------------------------------------------------------------------------------

function isMinified(file) {
  return /[.-]min\.js$/i.test(file);
}

function placeholder(index) {
  return '__xrmUnminified' + index + '__;';
}

// A bundle of one minified file is copied as is. Other bundles are minified in one Terser call, already minified
// files included, so the short names follow the whole bundle's content. compress: false keeps the code's structure.
// Files that stay unminified are swapped for placeholder statements and put back afterwards.
async function javascript(files, sources) {
  if (files.length === 1 && isMinified(files[0])) {
    return sources[0];
  }

  const input = {};
  for (const [index, file] of files.entries()) {
    input[file] = unminified.has(file) ? placeholder(index) : sources[index];
  }

  let { code } = await minify(input, { compress: false });

  for (const [index, file] of files.entries()) {
    if (!unminified.has(file)) {
      continue;
    }

    const marker = placeholder(index);
    if (code.split(marker).length !== 2) {
      throw new Error('Expected one placeholder for ' + file);
    }

    // The newlines end any trailing line comment before the next statement.
    code = code.replace(marker, () => '\n' + sources[index] + '\n;\n');
  }

  return code;
}

// Relative url() paths are rewritten for the stylesheet's new location in dist/.
function stylesheet(files, sources) {
  const cleanCss = new CleanCSS({ rebase: true, rebaseTo: dist, inline: ['none'] });
  const css = cleanCss.minify({ 'css/default.bundle.css': { styles: sources.join('\n') } });

  if (css.errors.length) {
    throw new Error(css.errors.join('\n'));
  }

  return css.styles;
}

function copy(files, sources) {
  return sources[0];
}

// ---------------------------------------------------------------------------------------------------------------------
// Bundling, skipping bundles whose inputs haven't changed since the last run
// ---------------------------------------------------------------------------------------------------------------------

mkdirSync(dist, { recursive: true });
mkdirSync(obj, { recursive: true });

const statePath = obj + 'state.json';
const previous = existsSync(statePath) ? JSON.parse(readFileSync(statePath, 'utf8')) : {};
const state = {};
const inputs = new Set();

// A change to this script or to the installed packages rebuilds every bundle.
const tools = createHash('sha256')
  .update(readFileSync(new URL(import.meta.url)))
  .update(readFileSync('../../package-lock.json'))
  .digest('hex');

function writeChanged(path, content) {
  if (!existsSync(path) || readFileSync(path, 'utf8') !== content) {
    writeFileSync(path, content);
  }
}

function read(name, file) {
  const text = readFileSync(file, 'utf8');

  // Serve the icon stylesheet with CRLF line endings.
  if (name === 'font-awesome') {
    return text.replace(/\r?\n/g, '\r\n');
  }

  return text.replace(/^﻿/, '').replaceAll('\r\n', '\n');
}

// Writes dist/<name>.bundle-<hash>.<ext> and returns its path.
async function bundle(name, ext, files, transform = javascript) {
  for (const file of files) {
    inputs.add(file);
  }

  const sources = files.map(file => read(name, file));
  const key = name + '.' + ext;
  const signature = createHash('sha256').update(JSON.stringify([tools, files, sources])).digest('hex');
  let output = previous[key]?.output;

  if (previous[key]?.signature !== signature || !output || !existsSync(output)) {
    const content = await transform(files, sources);

    // The MD5 prefix is only used for cache versioning.
    const hash = createHash('md5').update(content).digest('hex').slice(0, 10);
    output = dist + name + '.bundle-' + hash + '.' + ext;

    writeChanged(output, content);
    console.log('Built ' + output);
  }

  state[key] = { signature, output };
  return output;
}

const paths = {
  Preform: await bundle('preform.' + momentTag, 'js', preform),
  Bootstrap: await bundle('bootstrap', 'js', ['js/bootstrap.min.js']),
  PostPreform: await bundle('postpreform', 'js', postpreform),
  App: await bundle('app', 'js', app),
  FontAwesome: await bundle('font-awesome', 'css', ['css/glyphicons-font-awesome-migrate.min.css'], copy),
  PreformCss: await bundle('preform', 'css', styles, stylesheet),
};

// Only the timeago bundle depends on the request. BundlePaths selects it by CRM language ID.
const timeAgo = {};
for (const [lcid, language] of Object.entries(locales)) {
  const file = 'js/timeago/locales/jquery.timeago.' + language + '.js';
  timeAgo[lcid] = await bundle('default-' + lcid + '.' + momentTag, 'js', [file]);
}

// ---------------------------------------------------------------------------------------------------------------------
// Results
// ---------------------------------------------------------------------------------------------------------------------

// BundlePaths reads the manifest once. IIS doesn't serve bin, and a changed manifest restarts the application.
mkdirSync('bin', { recursive: true });
writeChanged(manifestPath, JSON.stringify({ ...paths, TimeAgo: timeAgo }, null, 2) + '\n');

// Only MSBuild reads these lists. outputs.txt is its completion stamp, so it's written last, every run.
writeChanged(statePath, JSON.stringify(state, null, 2));
writeChanged(obj + 'inputs.txt', [...inputs].join('\n'));
writeFileSync(obj + 'outputs.txt', Object.values(state).map(entry => entry.output).join('\n'));
