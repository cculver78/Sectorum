// Configuration
// Note: reCAPTCHA site keys are public by design and safe to expose in client-side code
const RECAPTCHA_SITE_KEY = '6LfBLk0sAAAAAMUgYrPYAcNJc61lNqk8kmhXudLb';

document.addEventListener('DOMContentLoaded', () => {
    window.contactFormLoadedAt = Date.now();
    // Intersection Observer for scroll animations
    const observerOptions = {
        threshold: 0.1
    };

    const observer = new IntersectionObserver((entries) => {
        entries.forEach(entry => {
            if (entry.isIntersecting) {
                entry.target.classList.add('fade-in');
            }
        });
    }, observerOptions);

    document.querySelectorAll('.feature-card').forEach(card => {
        observer.observe(card);
    });

    // Contact Form Handler
    const contactForm = document.getElementById('contact-form');
    if (contactForm) {
        contactForm.addEventListener('submit', async (e) => {
            e.preventDefault();

            const submitBtn = contactForm.querySelector('.submit-btn');
            const btnText = submitBtn.querySelector('.btn-text');
            const btnLoading = submitBtn.querySelector('.btn-loading');
            const successMsg = document.getElementById('form-success');
            const errorMsg = document.getElementById('form-error');
            const errorText = document.getElementById('error-text');

            // Basic validation
            const name = document.getElementById('contact-name').value;
            const email = document.getElementById('contact-email').value;
            const message = document.getElementById('contact-message').value;

            if (!name || !email || !message) {
                errorText.textContent = 'Please fill out all fields.';
                errorMsg.style.display = 'block';
                successMsg.style.display = 'none';
                return;
            }

            // Hide messages
            successMsg.style.display = 'none';
            errorMsg.style.display = 'none';

            // Show loading state
            submitBtn.disabled = true;
            btnText.style.display = 'none';
            btnLoading.style.display = 'inline';

            try {
                // Execute reCAPTCHA
                const token = await new Promise((resolve) => {
                    grecaptcha.enterprise.ready(() => {
                        grecaptcha.enterprise.execute(RECAPTCHA_SITE_KEY, { action: 'submit' }).then(resolve);
                    });
                });

                const honeypotEl = document.getElementById('contact-website');
                const formData = {
                    name: name,
                    email: email,
                    message: message,
                    recaptchaToken: token,
                    website: honeypotEl ? honeypotEl.value : '',
                    formLoadedAt: window.contactFormLoadedAt || 0
                };

                const response = await fetch('https://game.sectorum.net/api/Server/Contact', {
                    method: 'POST',
                    headers: {
                        'Content-Type': 'application/json'
                    },
                    body: JSON.stringify(formData)
                });

                const result = await response.json();

                if (response.ok && result.success) {
                    successMsg.style.display = 'block';
                    contactForm.reset();
                } else {
                    errorText.textContent = result.error || 'Something went wrong. Please try again.';
                    errorMsg.style.display = 'block';
                }
            } catch (error) {
                console.error(error);
                errorText.textContent = 'Unable to send message. Please try again later.';
                errorMsg.style.display = 'block';
            } finally {
                // Reset button state
                submitBtn.disabled = false;
                btnText.style.display = 'inline';
                btnLoading.style.display = 'none';
            }
        });
    }
});
