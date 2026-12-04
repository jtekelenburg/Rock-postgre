// Normalize legacy LESS mixin declarations in Ant Design Vue 3.
const fs = require("node:fs");
const path = require("node:path");
const root = path.dirname(require.resolve("ant-design-vue/package.json"));
const file = path.join(root, "lib", "style", "mixins", "typography.less");
const original = fs.readFileSync(file, "utf8");
// Only change whitespace between a mixin name and its parameter list.
const updated = original.replace(/^(\s*\.[\w-]+)[ \t]+(\([^\r\n]*\)[ \t]*\{)/gm, "$1$2");
if (updated !== original) {
    fs.writeFileSync(file, updated, "utf8");
    console.log("Normalized Ant Design Vue LESS mixin declarations.");
}
