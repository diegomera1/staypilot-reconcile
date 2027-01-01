import { test, expect } from "@playwright/test";
import { contract, identity } from "./contract.mjs";

test("the report, in-scope request and denied responses match the OpenAPI schemas", async ({
  request,
}) => {
  const { spec, checkResponse, validate } = await contract();
  expect(Object.keys(spec.paths)).toHaveLength(3);
  const response = await request.get("/api/health");
  checkResponse("/health", "get", 200, await response.json());
  const route = "/api/v1/properties/BRUMA/reconciliations";
  const where = "/v1/properties/{property}/reconciliations";
  const headers = identity("REVIEW_BRUMA_KEY");
  const line = {
    reference: "BRUMA-P1",
    kind: "deposit",
    amountCents: 2250,
    currency: "USD",
  };
  const ledger = { ...line, parent: null, state: "paid" };
  const entry = { ...line, lineId: "BRUMA-L1" };
  const sample = { source: "simulator", ledger: [ledger], statement: [entry] };
  validate(spec.components.schemas.Batch, sample);
  for (const [status, options] of [
    [200, { headers, data: sample }],
    [401, { data: sample }],
    [401, { headers: identity("REVIEW_RIO_KEY"), data: sample }],
    [400, { headers, data: { ...sample, guest: "private text" } }],
    [
      409,
      {
        headers,
        data: { ...sample, statement: [entry, { ...entry, amountCents: 1 }] },
      },
    ],
    [413, { headers, data: { ...sample, statement: ["x".repeat(262144)] } }],
    [415, { headers, data: "text" }],
    [
      422,
      {
        headers,
        data: { ...sample, statement: [{ ...entry, reference: "RIO-P1" }] },
      },
    ],
  ]) {
    const result = await request.post(route, options);
    expect(result.status()).toBe(status);
    const parsed = await result.json();
    checkResponse(where, "post", status, parsed);
    if (status === 200) expect(parsed.status).toBe("balanced");
  }
});

test("the eight fixed downloads are scoped and never show a submitted batch", async ({
  request,
}) => {
  const { checkResponse } = await contract();
  const path = "/v1/examples/{property}/{scenario}";
  for (const property of ["BRUMA", "RIO"]) {
    for (const scenario of ["offset", "duplicate", "cent", "clean"]) {
      const response = await request.get(
        "/api/v1/examples/" + property + "/" + scenario,
      );
      expect(response.status()).toBe(200);
      const value = await response.json();
      expect(value.status).toBe(
        scenario === "clean" ? "balanced" : "needs_review",
      );
      expect(value.property).toBe(property);
      expect(
        value.items.every((x) => x.reference.startsWith(property + "-")),
      ).toBeTruthy();
      expect(value.items.map((x) => x.reference)).not.toContain("BRUMA-P1");
      checkResponse(path, "get", 200, value);
    }
  }
  const absent = await request.get("/api/v1/examples/BRUMA/other");
  expect(absent.status()).toBe(404);
  checkResponse(path, "get", 404, await absent.json());
  expect((await request.get("/?property=invalid")).status()).toBe(400);
});
