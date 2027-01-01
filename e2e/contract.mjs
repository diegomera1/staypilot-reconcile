import { readFileSync } from "node:fs";
import Ajv from "ajv";
import addFormats from "ajv-formats";
import SwaggerParser from "@apidevtools/swagger-parser";
import { expect } from "@playwright/test";

export async function contract() {
  const spec = await SwaggerParser.validate("contract/openapi.json");
  const compiler = new Ajv({ strict: false, allErrors: true });
  addFormats(compiler);
  function validate(schema, payload) {
    const check = compiler.compile(schema);
    const valid = check(payload);
    expect(valid, JSON.stringify(check.errors)).toBe(true);
  }
  function checkResponse(path, verb, status, payload) {
    const schema =
      spec.paths[path][verb].responses[status].content["application/json"]
        .schema;
    validate(schema, payload);
  }
  return { spec, validate, checkResponse };
}

export function identity(name) {
  const lines = readFileSync(".local/service.env", "utf8")
    .trim()
    .split(/\r?\n/);
  const entry = lines.find((line) => line.startsWith(name + "="));
  if (!entry)
    throw new Error("Run python3 scripts/keys.py locally before testing.");
  return { Authorization: "Bearer " + entry.slice(name.length + 1) };
}
