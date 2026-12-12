// Run against a disposable, connected Planning Lab, like flows.js.
async (page) => {
  const checks = [];
  const check = (condition, name) => {
    if (!condition) throw new Error(name);
    checks.push(name);
  };
  const name = page.getByLabel("Project name", {exact:true});
  const raw = page.locator("#raw-json");
  const original = JSON.parse(await raw.inputValue());
  const duplicate = JSON.stringify(original).replace(
    /"hourlyRate":"[^"]*"/, '"hourlyRate":"50.00","hourlyRate":"0.00"');
  await page.locator("#import").setInputFiles({
    name:"duplicate.json",mimeType:"application/json",buffer:Buffer.from(duplicate)
  });
  await page.waitForFunction(() => /duplicate|Imported draft/.test(document.getElementById("status").textContent));
  check((await page.locator("#status").innerText()).includes("duplicate_property"),
    "File import rejects duplicate properties before normalization");
  check(JSON.parse(await raw.inputValue()).resources[0].hourlyRate === original.resources[0].hourlyRate,
    "Rejected import keeps the previous rate");
  await page.locator("summary").filter({hasText:"Advanced JSON editor"}).click();
  await raw.fill(duplicate);
  await page.locator("#apply-json").click();
  await page.waitForFunction(() => /duplicate|JSON applied/.test(document.getElementById("status").textContent));
  check((await page.locator("#status").innerText()).includes("duplicate_property"),
    "Advanced apply rejects duplicate properties");
  check(await page.locator("#export-reviewed").isDisabled(), "Rejected apply cannot enable validated export");
  await raw.fill(JSON.stringify(original));
  await page.locator("#apply-json").click();
  await page.waitForFunction(() => document.getElementById("status").textContent.includes("JSON applied"));

  let release, requested;
  const pending = new Promise(resolve => { requested = resolve; });
  const held = new Promise(resolve => { release = resolve; });
  const exampleRoute = async route => { requested(); await held; await route.continue(); };
  await page.route("**/api/examples/basic", exampleRoute);
  try {
    await page.locator("#example").selectOption("basic");
    await page.locator("#load-example").click();
    await pending;
    await name.fill("KEEP THIS NEW EDIT");
    release();
    await page.waitForFunction(() => /stale|Validation passed/.test(document.getElementById("status").textContent));
    check(await name.inputValue() === "KEEP THIS NEW EDIT", "Delayed example cannot overwrite newer edits");
    await name.press("Tab");
  } finally { release(); await page.unroute("**/api/examples/basic", exampleRoute); }

  // Hold the original-text check to cover overlapping imports and JSON edits.
  let releaseImport, importRequested;
  const importPending = new Promise(resolve => { importRequested = resolve; });
  const importHeld = new Promise(resolve => { releaseImport = resolve; });
  const validateRoute = async route => { importRequested(); await importHeld; await route.continue(); };
  await page.route("**/api/validate", validateRoute);
  try {
    await page.locator("#import").setInputFiles({
      name:"delayed.json",mimeType:"application/json",buffer:Buffer.from(JSON.stringify(original))
    });
    await importPending;
    await raw.fill(JSON.stringify({...original,name:"KEEP UNAPPLIED JSON"}));
    releaseImport();
    await page.waitForFunction(() => document.getElementById("status").textContent.includes("stale"));
    check((await raw.inputValue()).includes("KEEP UNAPPLIED JSON"), "Delayed import preserves newer unapplied JSON");
  } finally { releaseImport(); await page.unroute("**/api/validate", validateRoute); }
  let releaseOlder, olderRequested;
  const olderPending = new Promise(resolve => { olderRequested = resolve; });
  const olderHeld = new Promise(resolve => { releaseOlder = resolve; });
  const olderRoute = async route => {
    if (route.request().postData().includes("OLDER IMPORT")) { olderRequested(); await olderHeld; }
    await route.continue();
  };
  await page.route("**/api/validate", olderRoute);
  try {
    await page.locator("#import").setInputFiles({
      name:"older.json",mimeType:"application/json",buffer:Buffer.from(JSON.stringify({...original,name:"OLDER IMPORT"}))
    });
    await olderPending;
    await page.locator("#import").setInputFiles({
      name:"newer.json",mimeType:"application/json",buffer:Buffer.from(JSON.stringify({...original,name:"NEWER IMPORT"}))
    });
    await page.waitForFunction(() => document.getElementById("status").textContent.includes("Imported draft"));
    releaseOlder();
    await page.waitForFunction(() => document.getElementById("status").textContent.includes("stale"));
    check(await name.inputValue() === "NEWER IMPORT", "Overlapping imports keep the newest request");
  } finally { releaseOlder(); await page.unroute("**/api/validate", olderRoute); }
  let releaseApply, applyRequested;
  const applyPending = new Promise(resolve => { applyRequested = resolve; });
  const applyHeld = new Promise(resolve => { releaseApply = resolve; });
  const applyRoute = async route => { applyRequested(); await applyHeld; await route.continue(); };
  await page.route("**/api/validate", applyRoute);
  try {
    await raw.fill(JSON.stringify({...original,name:"PENDING APPLY"}));
    await page.locator("#apply-json").click(); await applyPending;
    await raw.fill(JSON.stringify({...original,name:"NEWER UNAPPLIED EDIT"}));
    releaseApply();
    await page.waitForFunction(() => document.getElementById("status").textContent.includes("stale"));
    check((await raw.inputValue()).includes("NEWER UNAPPLIED EDIT"), "Pending apply preserves subsequent raw edits");
  } finally { releaseApply(); await page.unroute("**/api/validate", applyRoute); }
  // Restore an applied draft, then check repairable semantic errors stay editable.
  await raw.fill(JSON.stringify({...original,dependencies:[{from:"missing",to:"complete",type:"FS",lagMinutes:0}]}));
  await page.locator("#apply-json").click();
  await page.waitForFunction(() => document.getElementById("status").textContent.includes("JSON applied"));
  check(!(await name.isDisabled()), "Structurally valid semantic errors remain editable");
  await raw.fill(JSON.stringify(original)); await page.locator("#apply-json").click();
  await page.waitForFunction(() => document.getElementById("status").textContent.includes("JSON applied"));
  return {passed:checks.length,checks};
}
