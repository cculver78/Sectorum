export const IS_DESKTOP_BUILD = import.meta.env.VITE_SECTORUM_DESKTOP === 'true';
import { getApprovedDesktopExternalUrl } from './desktopUrlPolicy';

export { getApprovedDesktopExternalUrl } from './desktopUrlPolicy';

export async function openExternalUrl(rawUrl: string): Promise<boolean> {
  if (IS_DESKTOP_BUILD) {
    const approvedUrl = getApprovedDesktopExternalUrl(rawUrl);
    if (!approvedUrl) return false;

    const { openUrl } = await import('@tauri-apps/plugin-opener');
    await openUrl(approvedUrl);
    return true;
  }

  window.open(rawUrl, '_blank', 'noopener,noreferrer');
  return true;
}

export function installDesktopExternalLinkHandler(onOpenError: () => void): () => void {
  if (!IS_DESKTOP_BUILD) return () => undefined;

  const handleClick = (event: MouseEvent) => {
    if (event.defaultPrevented || !event.isTrusted) return;
    if (!(event.target instanceof Element)) return;

    const anchor = event.target.closest<HTMLAnchorElement>('a[href]');
    if (!anchor) return;

    const destination = new URL(anchor.href, window.location.href);
    if (destination.origin === window.location.origin) return;

    event.preventDefault();
    event.stopImmediatePropagation();
    void openExternalUrl(destination.href)
      .then(opened => { if (!opened) onOpenError(); })
      .catch(onOpenError);
  };

  document.addEventListener('click', handleClick, true);
  return () => document.removeEventListener('click', handleClick, true);
}
