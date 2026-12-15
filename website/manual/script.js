document.addEventListener('DOMContentLoaded', () => {
    const menuBtn = document.getElementById('menu-btn');
    const sidebar = document.getElementById('sidebar');
    const sidebarToggle = document.getElementById('sidebar-toggle');
    const navLinks = document.querySelectorAll('.nav-links a');
    const sections = document.querySelectorAll('.chapter, section');

    // Toggle Mobile Sidebar
    if (menuBtn) {
        menuBtn.addEventListener('click', () => {
            sidebar.classList.add('active');
            document.body.style.overflow = 'hidden'; // Lock body scroll when drawer is open
        });
    }

    if (sidebarToggle) {
        sidebarToggle.addEventListener('click', () => {
            sidebar.classList.remove('active');
            document.body.style.overflow = ''; // Unlock body scroll
        });
    }

    // Reset body scroll lock if window is resized above mobile threshold
    window.addEventListener('resize', () => {
        if (window.innerWidth > 1024) {
            document.body.style.overflow = '';
        }
    });

    // Smooth Scrolling with Offset
    navLinks.forEach(link => {
        link.addEventListener('click', (e) => {
            e.preventDefault();
            const targetId = link.getAttribute('href');
            const targetSection = document.querySelector(targetId);

            if (targetSection) {
                // Close sidebar on mobile
                if (window.innerWidth <= 1024) {
                    sidebar.classList.remove('active');
                    document.body.style.overflow = ''; // Unlock body scroll
                }

                window.scrollTo({
                    top: targetSection.offsetTop - 20,
                    behavior: 'smooth'
                });
            }
        });
    });

    // Scroll Spy: Highlight active link on scroll
    window.addEventListener('scroll', () => {
        let current = '';

        sections.forEach(section => {
            const sectionTop = section.offsetTop;
            if (pageYOffset >= sectionTop - 100) {
                current = section.getAttribute('id');
            }
        });

        navLinks.forEach(link => {
            link.classList.remove('active');
            if (link.getAttribute('href') === `#${current}`) {
                link.classList.add('active');
            }
        });
    });

    // Search Feature
    const searchInput = document.getElementById('manual-search');
    const clearBtn = document.getElementById('search-clear-btn');
    
    // Create no results message element
    const contentArea = document.querySelector('.content');
    const noResultsDiv = document.createElement('div');
    noResultsDiv.id = 'no-results';
    noResultsDiv.className = 'card';
    noResultsDiv.style.display = 'none';
    noResultsDiv.style.textAlign = 'center';
    noResultsDiv.style.marginTop = '40px';
    noResultsDiv.innerHTML = '<h3>No Results Found</h3><p>Try searching for different keywords like "crew", "ship", "credits", etc.</p>';
    contentArea.appendChild(noResultsDiv);

    if (searchInput) {
        searchInput.addEventListener('input', () => {
            const query = searchInput.value.toLowerCase().trim();
            
            if (query === '') {
                clearSearch();
                return;
            }

            if (clearBtn) clearBtn.style.display = 'block';
            let visibleCount = 0;

            sections.forEach(section => {
                const sectionId = section.getAttribute('id');
                const text = section.textContent.toLowerCase();
                const title = section.querySelector('h1, h2, h3')?.textContent.toLowerCase() || '';
                
                // Hide welcome/intro banner unless the query explicitly matches it
                if (sectionId === 'intro' && !'introduction'.includes(query) && !'captain'.includes(query)) {
                    section.style.display = 'none';
                    const matchingLink = document.querySelector(`.nav-links a[href="#${sectionId}"]`);
                    if (matchingLink) {
                        matchingLink.parentElement.style.display = 'none';
                    }
                    return;
                }

                const matches = text.includes(query) || title.includes(query);
                
                if (matches) {
                    section.style.display = '';
                    visibleCount++;
                    const matchingLink = document.querySelector(`.nav-links a[href="#${sectionId}"]`);
                    if (matchingLink) {
                        matchingLink.parentElement.style.display = '';
                    }
                } else {
                    section.style.display = 'none';
                    const matchingLink = document.querySelector(`.nav-links a[href="#${sectionId}"]`);
                    if (matchingLink) {
                        matchingLink.parentElement.style.display = 'none';
                    }
                }
            });

            if (visibleCount === 0) {
                noResultsDiv.style.display = 'block';
            } else {
                noResultsDiv.style.display = 'none';
            }
        });
    }

    if (clearBtn) {
        clearBtn.addEventListener('click', () => {
            clearSearch();
        });
    }

    function clearSearch() {
        if (searchInput) searchInput.value = '';
        if (clearBtn) clearBtn.style.display = 'none';
        noResultsDiv.style.display = 'none';
        
        sections.forEach(section => {
            section.style.display = '';
            const sectionId = section.getAttribute('id');
            const matchingLink = document.querySelector(`.nav-links a[href="#${sectionId}"]`);
            if (matchingLink) {
                matchingLink.parentElement.style.display = '';
            }
        });
    }
});
