import { act, cleanup, fireEvent, render, renderHook, screen, waitFor } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import {
  OrganizationBrandingContext, announceOrganizationBranding, forgetBranding, organizationThemeVariables,
  readCachedBranding, rememberBranding, useLoadOrganizationBranding,
} from '../../src/shared/theme/organizationBranding';
import { organizationBrandingService } from '../../src/shared/services/organizationBrandingService';
import { announceOrganizationLogo } from '../../src/shared/hooks/useOrganizationLogo';
import PortalBrandingSection from '../../src/features/organization/components/settings/PortalBrandingSection';
import Sidebar from '../../src/features/dashboard/components/Sidebar';

vi.mock('../../src/shared/services/organizationBrandingService', () => ({
  organizationBrandingService: { get: vi.fn(), save: vi.fn(), reset: vi.fn() },
}));
vi.mock('@shared/hooks/useAuth', () => ({ useAuth: () => ({ user: {}, logout: vi.fn() }) }));
vi.mock('@shared/hooks/usePermission', () => ({ default: () => ({ hasPermission: () => true }) }));
vi.mock('@features/hr/hooks/useHrPermissions', () => ({ default: () => ({ canModule: () => true }) }));
vi.mock('@features/student/hooks/useStudentProgressAccess', () => ({ default: () => ({ progress: 100 }) }));

const KINI = {
  organizationId: 1, organizationName: 'KINI EduHub', logoUrl: '/uploads/organization-logos/1_kini.jpg', tagline: 'Learn by doing',
  configured: true, applyToPortals: true, primaryColor: '#F39924', secondaryColor: '#0F2A4A', accentColor: null, backgroundColor: null,
};
const ABC = {
  organizationId: 7, organizationName: 'ABC Academy', logoUrl: null, tagline: null,
  configured: true, applyToPortals: true, primaryColor: '#1F96B5', secondaryColor: '#123456', accentColor: '#F59E0B', backgroundColor: '#FFFFFF',
};
const UNBRANDED = { organizationId: 9, organizationName: 'New Institute', logoUrl: null, configured: false, applyToPortals: true, primaryColor: null, secondaryColor: null };

beforeEach(() => {
  localStorage.clear();
  vi.clearAllMocks();
});
afterEach(cleanup);

describe('branding cache', () => {
  it('only reads back a cache entry for the same organization and keeps one organization at a time', () => {
    rememberBranding(KINI);
    expect(readCachedBranding(1)).toMatchObject({ organizationName: 'KINI EduHub' });
    expect(readCachedBranding(7)).toBeNull();
    expect(readCachedBranding(undefined)).toBeNull();

    rememberBranding(ABC);
    expect(readCachedBranding(1)).toBeNull();
    expect(Object.keys(localStorage).filter((k) => k.startsWith('kini.orgBranding.'))).toEqual(['kini.orgBranding.7']);

    // A tampered entry stored under another organization's key is never used.
    localStorage.setItem('kini.orgBranding.1', JSON.stringify(ABC));
    expect(readCachedBranding(1)).toBeNull();

    forgetBranding();
    expect(readCachedBranding(7)).toBeNull();
  });

  it('only themes when colours are saved and applied to the portals', () => {
    expect(organizationThemeVariables(null)).toBeNull();
    expect(organizationThemeVariables(UNBRANDED)).toBeNull();
    expect(organizationThemeVariables({ ...ABC, applyToPortals: false })).toBeNull();
    const vars = organizationThemeVariables(ABC);
    expect(vars['--pb-primary']).toBe('#1F96B5');
    expect(vars['--pb-sidebar']).toBe('#123456');
    // Text on the dark sidebar is chosen for contrast.
    expect(vars['--pb-on-sidebar']).toBe('#FFFFFF');
  });
});

describe('useLoadOrganizationBranding', () => {
  it('loads the signed-in organization and never keeps the previous organization after switching', async () => {
    organizationBrandingService.get.mockResolvedValueOnce(KINI);
    const { result, rerender } = renderHook((props) => useLoadOrganizationBranding(props), { initialProps: { enabled: true, organizationId: 1 } });
    await waitFor(() => expect(result.current.organizationName).toBe('KINI EduHub'));
    expect(result.current.themeStyle['--pb-primary']).toBe('#F39924');
    expect(result.current.logoUrl).toContain('/uploads/organization-logos/1_kini.jpg');

    let resolveAbc;
    organizationBrandingService.get.mockReturnValueOnce(new Promise((r) => { resolveAbc = r; }));
    rerender({ enabled: true, organizationId: 7 });
    // Before ABC's branding arrives, nothing of KINI's is shown.
    expect(result.current.organizationName).toBe('');
    expect(result.current.themeStyle).toBeNull();
    await act(async () => resolveAbc(ABC));
    expect(result.current.organizationName).toBe('ABC Academy');
    expect(result.current.logoUrl).toBe('');
    expect(result.current.themeStyle['--pb-primary']).toBe('#1F96B5');
  });

  it('ignores a response that belongs to another organization', async () => {
    organizationBrandingService.get.mockResolvedValueOnce(KINI);
    const { result } = renderHook(() => useLoadOrganizationBranding({ enabled: true, organizationId: 7 }));
    await waitFor(() => expect(organizationBrandingService.get).toHaveBeenCalled());
    await act(async () => {});
    expect(result.current.branding).toBeNull();
    expect(readCachedBranding(1)).toBeNull();
  });

  it('shows the cached branding of the same organization at once after signing in again', async () => {
    rememberBranding(ABC);
    organizationBrandingService.get.mockReturnValueOnce(new Promise(() => {}));
    const { result } = renderHook(() => useLoadOrganizationBranding({ enabled: true, organizationId: 7 }));
    expect(result.current.organizationName).toBe('ABC Academy');
    expect(result.current.themeStyle['--pb-primary']).toBe('#1F96B5');
  });

  it('does nothing outside a tenant portal (Super Admin keeps platform branding)', () => {
    rememberBranding(KINI);
    const { result } = renderHook(() => useLoadOrganizationBranding({ enabled: false, organizationId: 1 }));
    expect(organizationBrandingService.get).not.toHaveBeenCalled();
    expect(result.current.branding).toBeNull();
    expect(result.current.themeStyle).toBeNull();
  });

  it('follows saved branding and logo changes announced in this window', async () => {
    organizationBrandingService.get.mockResolvedValueOnce(KINI);
    const { result } = renderHook(() => useLoadOrganizationBranding({ enabled: true, organizationId: 1 }));
    await waitFor(() => expect(result.current.organizationName).toBe('KINI EduHub'));

    act(() => announceOrganizationLogo('/uploads/organization-logos/1_new.png'));
    expect(result.current.logoUrl).toContain('1_new.png');
    expect(readCachedBranding(1).logoUrl).toBe('/uploads/organization-logos/1_new.png');

    act(() => announceOrganizationLogo(''));
    expect(result.current.logoUrl).toBe('');

    act(() => announceOrganizationBranding({ ...KINI, primaryColor: '#22C55E' }));
    expect(result.current.themeStyle['--pb-primary']).toBe('#22C55E');

    // Another organization's announcement is ignored.
    act(() => announceOrganizationBranding(ABC));
    expect(result.current.organizationName).toBe('KINI EduHub');
  });
});

describe('Sidebar brand', () => {
  const renderSidebar = (role, branding) => render(
    <MemoryRouter initialEntries={['/organization/dashboard']}>
      <OrganizationBrandingContext.Provider value={branding}>
        <Sidebar role={role} />
      </OrganizationBrandingContext.Provider>
    </MemoryRouter>,
  );

  it("shows the institute's own logo, falling back to its name when the logo fails", () => {
    renderSidebar('org-admin', { branding: KINI, logoUrl: 'http://api/uploads/organization-logos/1_kini.jpg', organizationName: 'KINI EduHub', tagline: '', themeStyle: null });
    const logo = screen.getByRole('img', { name: 'KINI EduHub' });
    expect(logo).toHaveAttribute('src', 'http://api/uploads/organization-logos/1_kini.jpg');
    fireEvent.error(logo);
    expect(screen.queryByRole('img', { name: 'KINI EduHub' })).not.toBeInTheDocument();
    expect(screen.getByText('KINI EduHub')).toBeInTheDocument();
  });

  it('shows the name, initials and tagline when the institute has no logo', () => {
    renderSidebar('mentor', { branding: ABC, logoUrl: '', organizationName: 'ABC Academy', tagline: 'Skills for life', themeStyle: null });
    expect(screen.getByText('ABC Academy')).toBeInTheDocument();
    expect(screen.getByText('AA')).toBeInTheDocument();
    expect(screen.getByText('Skills for life')).toBeInTheDocument();
    expect(screen.queryByText('KINI EduHub')).not.toBeInTheDocument();
  });
});

describe('PortalBrandingSection', () => {
  it('saves colours without sending an organization id and announces the saved branding', async () => {
    organizationBrandingService.get.mockResolvedValueOnce(UNBRANDED);
    organizationBrandingService.save.mockResolvedValueOnce({ ...UNBRANDED, configured: true, primaryColor: '#1F96B5', secondaryColor: '#123456' });
    const notify = vi.fn();
    const announced = vi.fn();
    window.addEventListener('kini:organization-branding-changed', announced);
    render(<PortalBrandingSection logoUrl="" notify={notify} />);

    await screen.findByRole('button', { name: /save portal colours/i });
    const [primaryInput, secondaryInput] = screen.getAllByPlaceholderText('#000000');
    fireEvent.change(primaryInput, { target: { value: '#1f96b5' } });
    fireEvent.change(secondaryInput, { target: { value: '#123456' } });
    fireEvent.click(screen.getByRole('button', { name: /save portal colours/i }));

    await waitFor(() => expect(organizationBrandingService.save).toHaveBeenCalledOnce());
    const payload = organizationBrandingService.save.mock.calls[0][0];
    expect(payload).toEqual({ primaryColor: '#1F96B5', secondaryColor: '#123456', accentColor: null, backgroundColor: null, tagline: null, applyToPortals: true });
    expect(payload).not.toHaveProperty('organizationId');
    await waitFor(() => expect(notify).toHaveBeenCalledWith('Portal branding saved.'));
    expect(announced).toHaveBeenCalled();
    expect(readCachedBranding(9)).toMatchObject({ primaryColor: '#1F96B5' });
    window.removeEventListener('kini:organization-branding-changed', announced);
  });

  it('blocks an invalid colour before calling the API and shows the server reason on failure', async () => {
    organizationBrandingService.get.mockResolvedValueOnce(UNBRANDED);
    const notify = vi.fn();
    render(<PortalBrandingSection logoUrl="" notify={notify} />);
    await screen.findByRole('button', { name: /save portal colours/i });
    fireEvent.click(screen.getByRole('button', { name: /save portal colours/i }));
    expect(organizationBrandingService.save).not.toHaveBeenCalled();
    expect(await screen.findByText(/Primary colour is required/)).toBeInTheDocument();

    const [primaryInput, secondaryInput] = screen.getAllByPlaceholderText('#000000');
    fireEvent.change(primaryInput, { target: { value: '#1F96B5' } });
    fireEvent.change(secondaryInput, { target: { value: '#123456' } });
    organizationBrandingService.save.mockRejectedValueOnce({ response: { status: 403, data: { success: false, message: 'Only the organization admin can change branding.' } } });
    fireEvent.click(screen.getByRole('button', { name: /save portal colours/i }));
    await waitFor(() => expect(notify).toHaveBeenCalledWith('Only the organization admin can change branding.', 'error'));
    expect(notify).not.toHaveBeenCalledWith('Portal branding saved.');
  });

  it('resets to the default theme after confirmation and keeps the logo', async () => {
    organizationBrandingService.get.mockResolvedValueOnce(ABC);
    organizationBrandingService.reset.mockResolvedValueOnce({ ...ABC, configured: false, primaryColor: null, secondaryColor: null, accentColor: null, backgroundColor: null });
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(true);
    const notify = vi.fn();
    render(<PortalBrandingSection logoUrl="" notify={notify} />);
    fireEvent.click(await screen.findByRole('button', { name: /reset to default/i }));
    expect(confirm).toHaveBeenCalled();
    await waitFor(() => expect(notify).toHaveBeenCalledWith('Portal branding reset to the default theme.'));
    expect(organizationThemeVariables(readCachedBranding(7))).toBeNull();
    confirm.mockRestore();
  });
});
