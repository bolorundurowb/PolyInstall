import fs from 'node:fs';

const schema = JSON.parse(fs.readFileSync('public/schema/v1.json', 'utf8'));
function resolve(node) {
  if (node.$ref) return schema.definitions[node.$ref.split('/').at(-1)];
  return node;
}
function typeOf(node) {
  const resolved = resolve(node);
  if (resolved.oneOf) return resolved.oneOf.map(typeOf).join(' or ');
  if (resolved.items) return 'array of ' + typeOf(resolved.items) + (resolved.type?.includes('null') ? ' or null' : '');
  return Array.isArray(resolved.type) ? resolved.type.join(' or ') : resolved.type || 'any';
}
function cell(value) {
  return String(value).replaceAll('|', '\\|').replaceAll('\n', ' ');
}
function rows(node, prefix = '') {
  const resolved = resolve(node);
  const branches = resolved.oneOf || [];
  if (branches.length) return branches.flatMap(branch => rows(branch, prefix));
  if (resolved.items) return rows(resolved.items, prefix + '[]');
  return Object.entries(resolved.properties || {}).flatMap(([name, field]) => {
    const key = prefix ? prefix + '.' + name : name;
    const attributes = resolve(field);
    const defaultValue = Object.hasOwn(attributes, 'default') ? JSON.stringify(attributes.default) : '—';
    const requirement = resolved.required?.includes(name) ? 'Required' : 'Optional in schema';
    return [[key, typeOf(field), requirement, defaultValue, attributes.description || '—'], ...rows(field, key)];
  });
}
const markdown = [
  '---',
  'title: Schema field index',
  'description: Generated field types and defaults from the published JSON schema.',
  '---',
  '',
  'This index is generated from the [published JSON schema](/PolyInstall/schema/v1.json). It records structural types, declared defaults and schema requirements. Semantic validation also enforces required values and combinations; use the [manifest overview](/PolyInstall/reference/manifest/) and relevant guide for those rules. An em dash means the schema does not declare a default or description.',
  '',
  '| Field | Type | Schema requirement | Declared default | Description |',
  '| --- | --- | --- | --- | --- |',
  ...rows(schema).map(([key, ...values]) => '| `' + key + '` | ' + values.map(cell).join(' | ') + ' |'),
  '',
].join('\n');
fs.writeFileSync('src/content/docs/reference/schema-fields.md', markdown);
