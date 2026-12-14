import { cleanup, fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import { MemoryRouter } from 'react-router-dom';
import OrganizationWebsite from '../../src/features/institute-site/pages/OrganizationWebsite';
import OrganizationWebsitePreview from '../../src/features/institute-site/pages/OrganizationWebsitePreview';
import { organizationWebsiteApi } from '../../src/shared/services/instituteSiteApi';
import toast from 'react-hot-toast';

vi.mock('../../src/shared/services/instituteSiteApi', () => ({
  organizationWebsiteApi: { get: vi.fn(), saveDraft: vi.fn(), publish: vi.fn(), preview: vi.fn(), unpublish: vi.fn() },
}));
vi.mock('react-hot-toast', () => ({ default: { success: vi.fn(), error: vi.fn() } }));
vi.mock('../../src/features/institute-site/components/WebsitePeoplePanels', () => ({ TestimonialsCard: () => null, MentorsCard: () => null }));
vi.mock('../../src/features/institute-site/templates', () => {
  const make = (name) => ({ name, Component: ({ site }) => <h1>{`${name} for ${site.institute.name}`}</h1> });
  return {
    WEBSITE_TEMPLATES: {
      'modern-academy': make('Modern Academy'), 'professional-institute': make('Professional Institute'),
      'tech-academy': make('Tech Academy'), 'premium-education': make('Premium Education'),
    },
    websiteTemplatePreviewPath: (id) => `/website-templates/${id}/preview`,
  };
});

const TEMPLATES = [
  ['modern-academy', 'Modern Academy'], ['professional-institute', 'Professional Institute'],
  ['tech-academy', 'Tech Academy'], ['premium-education', 'Premium Education'],
].map(([id, name]) => ({ id, name, description: `${name} design`, previewImage: `/img/${id}.png`, available: true }));

const settings = (template, extra = {}) => ({
  slug: 'kin', status: 'Published', live: true, hasUnpublishedChanges: false, canUseBanner: false, canUseSeo: false,
  concurrencyStamp: `stamp-${template}`, templates: TEMPLATES,
  draft: { template, tagline: 'Job-ready skills', about: null }, ...extra,
});

const radio = (name) => screen.getByRole('radio', { name: new RegExp(`^${name}`) });
const selectedRadios = () => screen.getAllByRole('radio').filter((r) => r.getAttribute('aria-checked') === 'true');

beforeEach(() => vi.clearAllMocks());
afterEach(cleanup);

it('selects exactly one design, marks the page unsaved and saves the chosen design with the draft', async () => {
  organizationWebsiteApi.get.mockResolvedValue(settings('modern-academy'));
  organizationWebsiteApi.saveDraft.mockResolvedValue(settings('tech-academy', { hasUnpublishedChanges: true }));
  render(<MemoryRouter><OrganizationWebsite /></MemoryRouter>);

  await screen.findByRole('radiogroup', { name: 'Website design' });
  expect(selectedRadios()).toEqual([radio('Modern Academy')]);
  const save = screen.getByRole('button', { name: 'Save draft' });
  expect(save).toBeDisabled();

  fireEvent.click(radio('Tech Academy'));
  expect(selectedRadios()).toEqual([radio('Tech Academy')]);
  expect(within(radio('Tech Academy')).getByText('Selected')).toHaveAttribute('aria-hidden', 'true');
  expect(within(radio('Modern Academy')).queryByText('Selected')).not.toBeInTheDocument();
  expect(screen.getByText(/You have unsaved changes/)).toBeInTheDocument();
  // Publishing needs the change saved first.
  expect(screen.getByRole('button', { name: /Publish/ })).toBeDisabled();

  fireEvent.click(radio('Premium Education'));
  fireEvent.click(radio('Tech Academy'));
  expect(selectedRadios()).toHaveLength(1);

  fireEvent.click(save);
  await waitFor(() => expect(organizationWebsiteApi.saveDraft).toHaveBeenCalledOnce());
  expect(organizationWebsiteApi.saveDraft.mock.calls[0][0]).toMatchObject({ template: 'tech-academy', concurrencyStamp: 'stamp-modern-academy' });
  expect(organizationWebsiteApi.saveDraft.mock.calls[0][0]).not.toHaveProperty('organizationId');
  await waitFor(() => expect(toast.success).toHaveBeenCalledWith('Draft saved. Publish to show it to visitors.'));
  // The page now reflects the server's saved draft: Tech Academy selected and nothing unsaved.
  expect(selectedRadios()).toEqual([radio('Tech Academy')]);
  expect(screen.queryByText(/You have unsaved changes/)).not.toBeInTheDocument();
  expect(screen.getByRole('button', { name: /Publish/ })).toBeEnabled();
});

it('reopening the page shows the saved design, and Discard returns to it', async () => {
  organizationWebsiteApi.get.mockResolvedValue(settings('tech-academy'));
  render(<MemoryRouter><OrganizationWebsite /></MemoryRouter>);
  await screen.findByRole('radiogroup', { name: 'Website design' });
  expect(selectedRadios()).toEqual([radio('Tech Academy')]);

  fireEvent.click(radio('Premium Education'));
  fireEvent.click(screen.getByRole('button', { name: 'Discard' }));
  expect(selectedRadios()).toEqual([radio('Tech Academy')]);
});

it('shows success for publishing only after the server confirms, and keeps the page on failure', async () => {
  organizationWebsiteApi.get.mockResolvedValue(settings('tech-academy', { hasUnpublishedChanges: true }));
  organizationWebsiteApi.publish.mockRejectedValueOnce({ response: { status: 409, data: { success: false, code: 'TEMPLATE_NOT_IN_PLAN', message: "Tech Academy isn't included in your plan. Choose another design." } } });
  render(<MemoryRouter><OrganizationWebsite /></MemoryRouter>);
  fireEvent.click(await screen.findByRole('button', { name: /Publish/ }));
  await waitFor(() => expect(toast.error).toHaveBeenCalled());
  expect(toast.success).not.toHaveBeenCalled();
  expect(selectedRadios()).toEqual([radio('Tech Academy')]);

  organizationWebsiteApi.publish.mockResolvedValueOnce(settings('tech-academy'));
  fireEvent.click(screen.getByRole('button', { name: /Publish/ }));
  await waitFor(() => expect(toast.success).toHaveBeenCalledWith('Website published.'));
});

it('the draft preview renders the design of the saved draft', async () => {
  organizationWebsiteApi.preview.mockResolvedValue({
    site: { template: 'tech-academy', name: 'KINI', organizationId: 1, courses: [], batches: [], theme: null },
  });
  render(<OrganizationWebsitePreview />);
  expect(await screen.findByRole('heading', { name: 'Tech Academy for KINI' })).toBeInTheDocument();
  expect(screen.queryByText(/Modern Academy/)).not.toBeInTheDocument();
});
