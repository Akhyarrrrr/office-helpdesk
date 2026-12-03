import { expect, Page } from '@playwright/test';

export type Role = 'Employee' | 'Technician';

/** Starts a private demo workspace from the landing page. */
export async function startDemo(page: Page, role: Role): Promise<void> {
  await page.goto('/');
  await page.getByRole('button', { name: `Start as ${role}` }).click();
  await expect(page).toHaveURL(role === 'Employee' ? /\/requests$/ : /\/board$/);
}

/** Uses the header switcher; demo workspaces only. */
export async function switchTo(page: Page, name: string, home: RegExp): Promise<void> {
  await page.getByRole('button', { name: /switch person/ }).click();
  await page.getByRole('menuitemradio', { name: new RegExp(name) }).click();
  await expect(page).toHaveURL(home);
}

/** Walks the report flow as an employee. Returns the ticket URL path and its reference. */
export async function reportProblem(
  page: Page,
  title: string,
  description: string,
): Promise<{ path: string; reference: string }> {
  await page.getByRole('link', { name: 'Report a problem' }).click();
  await page.getByRole('button', { name: /Network & Wi-Fi/ }).click();
  await expect(page.getByRole('heading', { name: 'Did this fix it?' })).toBeVisible();
  await page.getByRole('button', { name: 'No, continue' }).click();
  await page.getByLabel('Title').fill(title);
  await page.getByLabel("What's happening?").fill(description);
  await page.getByRole('button', { name: 'Send to IT' }).click();
  await expect(page).toHaveURL(/\/requests\/[0-9a-f-]{36}$/);
  await expect(page.getByRole('heading', { name: title })).toBeVisible();
  const reference = (await page.getByText(/^HD-\d+ · /).innerText()).split(' · ')[0];
  return { path: new URL(page.url()).pathname, reference };
}
