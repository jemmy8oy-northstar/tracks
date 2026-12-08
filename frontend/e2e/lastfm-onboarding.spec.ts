import { test, expect } from '@playwright/test';
import { mockApi, mockMe } from './mocks';

/** BEH-CONNECT-5: a runner with no Spotify slot is walked through Last.fm instead. */

test('BEH-CONNECT-5: with Last.fm switched off a runner without Spotify sees only Connect Spotify (BEH-CONNECT-5)', async ({ page }) => {
  // The slot is full but Last.fm is off: nothing about Last.fm may appear.
  await mockApi(page, { athleteId: 1, spotifyConnected: false, spotifySlotFree: false, lastFmAvailable: false });
  await page.goto('./');

  await expect(page.getByRole('link', { name: 'Connect Spotify' })).toBeVisible();
  await expect(page.getByText('Last.fm')).toHaveCount(0);
  await expect(page.getByRole('textbox', { name: 'Last.fm username' })).toHaveCount(0);
});

test('BEH-CONNECT-5: while a Spotify slot is free Connect Spotify is offered even with Last.fm on (BEH-CONNECT-5)', async ({ page }) => {
  await mockApi(page, { athleteId: 1, spotifyConnected: false, spotifySlotFree: true, lastFmAvailable: true });
  await page.goto('./');

  await expect(page.getByRole('link', { name: 'Connect Spotify' })).toBeVisible();
  await expect(page.getByText('Last.fm')).toHaveCount(0);
});

test('BEH-CONNECT-5: with no slot and Last.fm on, three steps are shown and saving sends the username (BEH-CONNECT-5)', async ({ page }) => {
  await mockApi(page, { athleteId: 1, spotifyConnected: false, spotifySlotFree: false, lastFmAvailable: true });
  let body: unknown;
  await page.route('**/api/me/lastfm', async (route) => {
    expect(route.request().method()).toBe('PUT');
    body = route.request().postDataJSON();
    await mockMe(page, { athleteId: 1, spotifyConnected: false, spotifySlotFree: false, lastFmAvailable: true, lastFmUsername: 'runner_one' });
    await route.fulfill({ status: 204 });
  });
  await page.goto('./');

  await expect(page.getByRole('link', { name: 'Connect Spotify' })).toHaveCount(0);
  const steps = page.getByRole('listitem').filter({ hasText: /Last\.fm/ });
  await expect(steps).toHaveCount(3);
  await expect(page.getByRole('link', { name: 'last.fm/join' })).toHaveAttribute('href', 'https://www.last.fm/join');
  await expect(page.getByRole('link', { name: 'Last.fm settings' })).toHaveAttribute('href', 'https://www.last.fm/settings/applications');

  await page.getByRole('textbox', { name: 'Last.fm username' }).fill('runner_one');
  await page.getByRole('button', { name: 'Save' }).click();

  await expect(page.getByText('runner_one')).toBeVisible();
  await expect(page.getByRole('button', { name: 'Disconnect Last.fm' })).toBeVisible();
  expect(body).toEqual({ username: 'runner_one' });
});

test('BEH-CONNECT-5: a refused username shows the reason inline and keeps the form (BEH-CONNECT-5)', async ({ page }) => {
  await mockApi(page, { athleteId: 1, spotifyConnected: false, spotifySlotFree: false, lastFmAvailable: true });
  await page.route('**/api/me/lastfm', (route) =>
    route.fulfill({ status: 400, json: { title: 'Bad Request', detail: 'A Last.fm username is 2 to 15 letters, digits, _ or -, and starts with a letter.' } }),
  );
  await page.goto('./');

  await page.getByRole('textbox', { name: 'Last.fm username' }).fill('1bad');
  await page.getByRole('button', { name: 'Save' }).click();

  await expect(page.getByRole('alert')).toContainText('A Last.fm username is 2 to 15');
  await expect(page.getByRole('textbox', { name: 'Last.fm username' })).toBeVisible();
});

test('BEH-CONNECT-5: a saved username is shown with a way to disconnect it (BEH-CONNECT-5)', async ({ page }) => {
  await mockApi(page, { athleteId: 1, spotifyConnected: false, spotifySlotFree: false, lastFmAvailable: true, lastFmUsername: 'runner_one' });
  let deleted = false;
  await page.route('**/api/me/lastfm', async (route) => {
    deleted = route.request().method() === 'DELETE';
    await mockMe(page, { athleteId: 1, spotifyConnected: false, spotifySlotFree: false, lastFmAvailable: true, lastFmUsername: null });
    await route.fulfill({ status: 204 });
  });
  await page.goto('./');

  await expect(page.getByText('runner_one')).toBeVisible();
  await expect(page.getByRole('link', { name: 'Connect Spotify' })).toHaveCount(0);
  await expect(page.getByRole('textbox', { name: 'Last.fm username' })).toHaveCount(0);

  await page.getByRole('button', { name: 'Disconnect Last.fm' }).click();

  await expect(page.getByRole('textbox', { name: 'Last.fm username' })).toBeVisible();
  expect(deleted).toBe(true);
});

test('BEH-CONNECT-5: onboarding screenshot at phone width (BEH-CONNECT-5)', async ({ page }) => {
  await mockApi(page, { athleteId: 1, spotifyConnected: false, spotifySlotFree: false, lastFmAvailable: true });
  await page.setViewportSize({ width: 390, height: 844 });
  await page.goto('./');

  await expect(page.getByRole('button', { name: 'Save' })).toBeVisible();
  await page.screenshot({ path: 'e2e/screenshots/connect-5-lastfm-onboarding.png', fullPage: true, animations: 'disabled' });
});
