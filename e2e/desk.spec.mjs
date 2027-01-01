import { readFileSync } from "node:fs";
import { AxeBuilder } from "@axe-core/playwright";
import { expect, test } from "@playwright/test";

async function download(page, item) {
  const ready = page.waitForEvent("download");
  await item.click();
  const file = await ready;
  return [
    file.suggestedFilename(),
    JSON.parse(readFileSync(await file.path(), "utf8")),
  ];
}

test("zero net difference does not erase offsetting exceptions or change the underlying report", async ({
  page,
}) => {
  const writes = [];
  page.on("request", (req) => {
    if (req.method() !== "GET") writes.push(req.method());
  });
  await page.goto("/");
  await expect(page.locator(".difference")).toHaveText("$0.00");
  await expect(page.locator(".state")).toHaveText("Needs review");
  await page.locator(".filters a").filter({ hasText: "Exceptions" }).click();
  await expect(page.locator(".record")).toHaveCount(2);
  await page.locator('[data-flag="BRUMA-P110"]').click();
  await page.locator('[data-reference="BRUMA-P999"] summary').click();
  await page.locator('[data-flag="BRUMA-P999"]').click();
  await expect(page.locator("#count")).toHaveText("2");
  const [noteName, note] = await download(page, page.locator("#save"));
  expect(noteName).toBe("BRUMA-offset-follow-up.json");
  expect(note.items).toEqual([
    {
      reference: "BRUMA-P110",
      reason: "Missing line",
      differenceCents: -10080,
    },
    {
      reference: "BRUMA-P999",
      reason: "Unlinked line",
      differenceCents: 10080,
    },
  ]);
  const [reportName, report] = await download(page, page.locator("a.download"));
  expect(reportName).toBe("BRUMA-offset-report.json");
  expect(report.totals.references).toBe(7);
  expect(report.totals.exceptions).toBe(2);
  expect(report.status).toBe("needs_review");
  expect(report.totals.differenceCents).toBe(0);
  expect(writes).toEqual([]);
});

test("flags survive a reload but never migrate to the other team or sample", async ({
  page,
}) => {
  await page.goto("/");
  await page.locator(".action:visible").first().click();
  await page.reload();
  await expect(page.locator("#count")).toHaveText("1");
  await page.getByRole("link", { name: "Río Claro Camp" }).click();
  await expect(page.locator("#count")).toHaveText("0");
  await page.getByRole("link", { name: "Casa Bruma" }).click();
  await expect(page.locator("#count")).toHaveText("1");
  await page.getByRole("link", { name: /One cent drift/ }).click();
  await expect(page.locator("#count")).toHaveText("0");
  await expect(page.locator(".difference")).toHaveText("+$0.01");
  await page.getByRole("link", { name: /Wrong reference/ }).click();
  await page.getByRole("button", { name: "Remove BRUMA-P110" }).click();
  await expect(page.locator("#save")).toBeDisabled();
  await expect(page.locator("#follow")).toBeFocused();
});

test("an identical delivery is excluded, a second refund identity is kept", async ({
  page,
}) => {
  await page.goto("/?property=BRUMA&batch=duplicate");
  await expect(page.locator(".toolbar small")).toHaveText("1 replay ignored");
  await expect(page.locator(".record[open]")).toContainText("Two postings");
  await expect(page.locator(".record[open]")).toContainText(
    "Parent BRUMA-P330",
  );
  await expect(page.locator(".record[open] .line-note span")).toHaveCount(3);
  await expect(page.locator(".difference")).toHaveText("−$58.80");
  await page.getByRole("link", { name: /Exact match/ }).click();
  await expect(page.locator(".state")).toHaveText("Balanced");
  await expect(page.locator(".toolbar small")).toHaveText("1 replay ignored");
  await page.getByRole("link", { name: /Exceptions/ }).click();
  await expect(page.locator(".empty")).toContainText("No movements");
  await page.getByRole("link", { name: "View all" }).click();
  await expect(page.locator(".record")).toHaveCount(6);
});

test("only in-scope flags can be loaded or exported, even from stale tab data", async ({
  page,
}) => {
  await page.goto("/");
  await page.evaluate(() =>
    sessionStorage.setItem(
      "training-v1.BRUMA.offset",
      JSON.stringify(["RIO-P510", "BRUMA-P111", "BRUMA-P999", "BRUMA-P999"]),
    ),
  );
  await page.reload();
  await expect(page.locator("#items li")).toHaveCount(1);
  const [, note] = await download(page, page.locator("#save"));
  expect(note.items.map((item) => item.reference)).toEqual(["BRUMA-P999"]);
});

test("without scripts keyboard navigation, native disclosure and report download still work", async ({
  browser,
  baseURL,
}) => {
  const page = await browser.newPage({ javaScriptEnabled: false, baseURL });
  const network = [];
  page.on("request", (req) => {
    if (!req.url().startsWith(baseURL + "/")) network.push(req.url());
  });
  const resp = await page.goto("/");
  expect(resp.headers()["content-security-policy"]).toContain(
    "default-src 'none'",
  );
  await page.keyboard.press("Tab");
  await expect(page.locator(".skip")).toBeFocused();
  await page.keyboard.press("Enter");
  await expect(page.locator("#movements")).toBeFocused();
  await page.keyboard.press("Tab");
  await expect(page.locator(".filters a").first()).toBeFocused();
  const second = page.locator(".record summary").nth(1);
  await second.focus();
  await page.keyboard.press("Enter");
  await expect(page.locator(".record").nth(1).locator(".detail")).toBeVisible();
  await expect(page.locator("[data-review]")).not.toBeVisible();
  const [, report] = await download(page, page.locator("a.download"));
  expect(report.property).toBe("BRUMA");
  expect(network).toEqual([]);
  await page.close();
});

test("the report fits at narrow screen sizes and sampled states pass axe checks", async ({
  page,
}) => {
  for (const [width, path] of [
    [320, "/?property=RIO&batch=duplicate"],
    [390, "/?batch=offset"],
    [620, "/?batch=cent"],
    [891, "/?view=exception&batch=clean"],
    [1280, "/?view=exception&batch=clean"],
    [1440, "/?batch=cent"],
  ]) {
    await page.setViewportSize({ width, height: 870 });
    await page.goto(path);
    await page.evaluate(() => document.fonts.ready);
    expect(
      await page.evaluate(() => document.documentElement.scrollWidth),
    ).toBeLessThanOrEqual(width);
    if (width === 620 || width === 891) continue;
    if (width === 390) await page.locator('[data-flag="BRUMA-P110"]').click();
    const result = await new AxeBuilder({ page })
      .withTags(["wcag2a", "wcag2aa", "wcag21a", "wcag21aa", "wcag22aa"])
      .analyze();
    expect(
      result.violations.map((v) => [
        v.id,
        v.nodes.slice(0, 3).map((n) => [n.target, n.failureSummary]),
      ]),
    ).toEqual([]);
  }
});
