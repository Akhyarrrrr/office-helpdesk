import { expect, test } from '@playwright/test';
import { reportProblem, startDemo, switchTo } from './helpers';

test('report, triage, resolve and confirm across a role switch', async ({ page }) => {
  const title = `Wi-Fi drops in Room B ${Date.now()}`;
  const reply = 'Restarted the access point in Room B. Try again now.';
  const note = 'Firmware is two versions behind, schedule an update.';

  await startDemo(page, 'Employee');
  const { reference } = await reportProblem(page, title, 'It disconnects every few minutes.');

  await switchTo(page, 'Arif', /\/board$/);
  await page.getByRole('button', { name: `Actions for ${reference}` }).click();
  await page.getByRole('menuitem', { name: 'Claim' }).click();
  await page.getByRole('link', { name: title }).click();
  await expect(page.getByRole('heading', { name: title })).toBeVisible();

  await page.getByLabel('Reply to Maya').fill(reply);
  await page.getByRole('button', { name: 'Send reply' }).click();
  await expect(page.getByText(reply)).toBeVisible();

  await page.getByRole('tab', { name: 'Internal note' }).click();
  await page.getByLabel('Internal note').fill(note);
  await page.getByRole('button', { name: 'Add note' }).click();
  await expect(page.getByText(note)).toBeVisible();

  await page.getByRole('button', { name: 'Resolve' }).click();
  await page.getByLabel('What fixed it?').fill('Rebooted the access point.');
  await page.getByRole('button', { name: 'Resolve', exact: true }).last().click();
  await expect(page.getByText(/marked this fixed/)).toBeVisible();

  await switchTo(page, 'Maya', /\/requests$/);
  await page.getByRole('link', { name: title }).click();
  await expect(page.getByText(reply)).toBeVisible();
  await expect(page.getByText(note)).toHaveCount(0);
  await expect(page.getByText(/Internal note/)).toHaveCount(0);

  await page.getByRole('button', { name: "Yes, it's fixed" }).click();
  await expect(page.getByText('This request is closed.')).toBeVisible();
  await expect(page.getByText('Confirmed fixed')).toBeVisible();
});

test('a quick fix that works creates no ticket', async ({ page }) => {
  await startDemo(page, 'Employee');
  const summary = page.getByText(/^\d+ open\.|^Nothing is open right now\./);
  const before = await summary.innerText();

  await page.getByRole('link', { name: 'Report a problem' }).click();
  await page.getByRole('button', { name: /Network & Wi-Fi/ }).click();
  await page.getByRole('button', { name: 'Yes, that fixed it' }).click();
  await expect(page.getByText('Glad that worked.')).toBeVisible();

  await page.getByRole('link', { name: 'Back to my requests' }).click();
  await expect(page).toHaveURL(/\/requests$/);
  await expect(summary).toHaveText(before);
});

test('a resolution shows up in an open request without a reload', async ({ page, browser }) => {
  const title = `Printer jams on page two ${Date.now()}`;
  await startDemo(page, 'Employee');
  const { path } = await reportProblem(page, title, 'Second page always jams.');

  // A second browser context shares this workspace through the same cookies, then becomes Arif.
  const technician = await browser.newContext({
    storageState: await page.context().storageState(),
  });
  const tech = await technician.newPage();
  await tech.goto(path);
  await switchTo(tech, 'Arif', /\/board$/);
  await tech.goto(path.replace('/requests/', '/tickets/'));
  await tech.getByRole('button', { name: 'Claim this ticket' }).click();
  await tech.getByRole('button', { name: 'Resolve' }).click();
  await tech.getByLabel('What fixed it?').fill('Cleared the paper path.');
  await tech.getByRole('button', { name: 'Resolve', exact: true }).last().click();

  // The employee page was never reloaded or navigated.
  await expect(page.getByRole('button', { name: "Yes, it's fixed" })).toBeVisible();
  await technician.close();
});

test("one demo workspace cannot open another workspace's ticket", async ({ page, browser }) => {
  const title = `Secret budget laptop ${Date.now()}`;
  await startDemo(page, 'Employee');
  const { path } = await reportProblem(page, title, 'Only this workspace may see it.');

  const other = await browser.newContext();
  const stranger = await other.newPage();
  await startDemo(stranger, 'Employee');
  await stranger.goto(path);
  await expect(stranger.getByRole('alert')).toHaveText("We couldn't find that.");
  await expect(stranger.getByText(title)).toHaveCount(0);
  await other.close();
});
