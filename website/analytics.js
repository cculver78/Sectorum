(() => {
    const GAME_HOST = 'game.sectorum.net';

    function ctaLocation(anchor) {
        if (anchor.closest('nav')) return 'navigation';
        if (anchor.closest('footer')) return 'footer';
        return 'content';
    }

    document.addEventListener('click', (event) => {
        if (typeof window.gtag !== 'function' || !(event.target instanceof Element)) return;

        const anchor = event.target.closest('a[href]');
        if (!(anchor instanceof HTMLAnchorElement)) return;

        const destination = new URL(anchor.href, window.location.href);
        if (destination.hostname !== GAME_HOST) return;

        window.gtag('event', 'play_click', {
            cta_location: ctaLocation(anchor),
            source_page: window.location.pathname,
        });
    });
})();
