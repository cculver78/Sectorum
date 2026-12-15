import { FormEvent, useState, useMemo } from 'react';
import { sectorumApi } from '../api/client';
import { trackEvent } from '../analytics';

function normalizeLoginId(value: string) {
  return value.toLowerCase().replace(/[^a-z0-9]/g, '');
}

interface EnlistScreenProps {
  onReturnToLogin: () => void;
  onSuccess: (email: string) => void;
}

export function EnlistScreen({ onReturnToLogin, onSuccess }: EnlistScreenProps) {
  const [loginIdRaw, setLoginIdRaw] = useState('');
  const [passwordRaw, setPasswordRaw] = useState('');
  const [confirmPasswordRaw, setConfirmPasswordRaw] = useState('');
  const [securityQuestionRaw, setSecurityQuestionRaw] = useState('');
  const [securityAnswerRaw, setSecurityAnswerRaw] = useState('');
  const [emailRaw, setEmailRaw] = useState('');

  const [isSubmitting, setIsSubmitting] = useState(false);
  const [serverError, setServerError] = useState<string | null>(null);
  
  // Touched state to only show errors after the user interacts
  const [touched, setTouched] = useState<Record<string, boolean>>({});

  const handleBlur = (field: string) => {
    setTouched((prev) => ({ ...prev, [field]: true }));
  };

  const loginId = normalizeLoginId(loginIdRaw);
  const password = passwordRaw.trim();
  const confirmPassword = confirmPasswordRaw.trim();
  const securityQuestion = securityQuestionRaw.trim();
  const securityAnswer = securityAnswerRaw.trim().toLowerCase();
  const email = emailRaw.trim().toLowerCase();

  const errors = useMemo(() => {
    const errs: Record<string, string> = {};
    
    if (loginId.length < 3) errs.loginId = 'Login ID must be at least 3 characters.';
    if (loginId.length > 50) errs.loginId = 'Login ID must be at most 50 characters.';
    if (!loginId) errs.loginId = 'Login ID is required.';

    if (password.length < 8) errs.password = 'Password must be at least 8 characters.';
    if (password.length > 100) errs.password = 'Password must be at most 100 characters.';
    if (!password) errs.password = 'Password is required.';

    if (confirmPassword && password !== confirmPassword) {
      errs.confirmPassword = 'Passwords do not match.';
    }

    if (securityQuestion.length < 10) errs.securityQuestion = 'Security question must be at least 10 characters.';
    if (securityQuestion.length > 500) errs.securityQuestion = 'Security question must be at most 500 characters.';
    if (!securityQuestion) errs.securityQuestion = 'Security question is required.';

    if (securityAnswer.length < 3) errs.securityAnswer = 'Security answer must be at least 3 characters.';
    if (securityAnswer.length > 500) errs.securityAnswer = 'Security answer must be at most 500 characters.';
    if (!securityAnswer) errs.securityAnswer = 'Security answer is required.';

    const emailPattern = /^[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}$/;
    if (!emailPattern.test(email)) errs.email = 'Enter a valid email address.';
    if (email.length > 255) errs.email = 'Email must be at most 255 characters.';
    if (!email) errs.email = 'Email is required.';

    return errs;
  }, [loginId, password, confirmPassword, securityQuestion, securityAnswer, email]);

  const isValid = Object.keys(errors).length === 0;

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setTouched({
      loginId: true,
      password: true,
      confirmPassword: true,
      securityQuestion: true,
      securityAnswer: true,
      email: true,
    });

    if (!isValid || isSubmitting) return;

    setIsSubmitting(true);
    setServerError(null);

    try {
      await sectorumApi.createAccount(
        loginId,
        password,
        securityQuestion,
        securityAnswer,
        email
      );
      trackEvent('registration_complete', { method: 'traditional' });
      onSuccess(email);
    } catch (err) {
      if (err instanceof Error) {
        setServerError(err.message);
      } else {
        setServerError('An unexpected error occurred during enlistment.');
      }
    } finally {
      setIsSubmitting(false);
    }
  }

  return (
    <div className="enlist-modal-backdrop" onClick={onReturnToLogin}>
      <div className="enlist-modal" onClick={(e) => e.stopPropagation()} role="dialog" aria-modal="true" aria-labelledby="enlist-heading">
        <button type="button" className="enlist-modal-close" onClick={onReturnToLogin} aria-label="Close enlistment form">
          <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d="M18 6 6 18M6 6l12 12" /></svg>
        </button>

        <div className="enlist-modal-header">
          <span className="status-dot" aria-hidden="true" />
          <p id="enlist-heading">NEW COMMANDER ENLISTMENT</p>
          <span className="enlist-subtitle">Create an account to enter the galaxy.</span>
        </div>

        <form className="enlist-modal-form" onSubmit={handleSubmit} noValidate>
          <div className="enlist-fields-grid">
            <div className="login-field">
              <label htmlFor="enlist-login-id">Login ID</label>
              <div className="login-input-wrap">
                <input
                  id="enlist-login-id"
                  autoComplete="username"
                  value={loginIdRaw}
                  onChange={(e) => setLoginIdRaw(e.target.value)}
                  onBlur={() => handleBlur('loginId')}
                  placeholder="Enter callsign"
                  required
                  maxLength={50}
                  aria-invalid={touched.loginId && !!errors.loginId}
                  aria-describedby={touched.loginId && errors.loginId ? 'enlist-login-id-error' : undefined}
                />
              </div>
              {touched.loginId && errors.loginId && (
                <div id="enlist-login-id-error" className="login-error enlist-error">{errors.loginId}</div>
              )}
            </div>

            <div className="login-field">
              <label htmlFor="enlist-email">Email</label>
              <div className="login-input-wrap">
                <input
                  id="enlist-email"
                  type="email"
                  autoComplete="email"
                  value={emailRaw}
                  onChange={(e) => setEmailRaw(e.target.value)}
                  onBlur={() => handleBlur('email')}
                  placeholder="commander@example.com"
                  required
                  maxLength={255}
                  aria-invalid={touched.email && !!errors.email}
                  aria-describedby={touched.email && errors.email ? 'enlist-email-error' : undefined}
                />
              </div>
              {touched.email && errors.email && (
                <div id="enlist-email-error" className="login-error enlist-error">{errors.email}</div>
              )}
            </div>

            <div className="login-field">
              <label htmlFor="enlist-password">Password</label>
              <div className="login-input-wrap">
                <input
                  id="enlist-password"
                  type="password"
                  autoComplete="new-password"
                  value={passwordRaw}
                  onChange={(e) => setPasswordRaw(e.target.value)}
                  onBlur={() => handleBlur('password')}
                  placeholder="••••••••"
                  required
                  maxLength={100}
                  aria-invalid={touched.password && !!errors.password}
                  aria-describedby={touched.password && errors.password ? 'enlist-password-error' : undefined}
                />
              </div>
              {touched.password && errors.password && (
                <div id="enlist-password-error" className="login-error enlist-error">{errors.password}</div>
              )}
            </div>

            <div className="login-field">
              <label htmlFor="enlist-confirm-password">Confirm Password</label>
              <div className="login-input-wrap">
                <input
                  id="enlist-confirm-password"
                  type="password"
                  autoComplete="new-password"
                  value={confirmPasswordRaw}
                  onChange={(e) => setConfirmPasswordRaw(e.target.value)}
                  onBlur={() => handleBlur('confirmPassword')}
                  placeholder="••••••••"
                  required
                  maxLength={100}
                  aria-invalid={touched.confirmPassword && !!errors.confirmPassword}
                  aria-describedby={touched.confirmPassword && errors.confirmPassword ? 'enlist-confirm-password-error' : undefined}
                />
              </div>
              {touched.confirmPassword && errors.confirmPassword && (
                <div id="enlist-confirm-password-error" className="login-error enlist-error">{errors.confirmPassword}</div>
              )}
            </div>

            <div className="login-field">
              <label htmlFor="enlist-security-question">Security Question</label>
              <div className="login-input-wrap">
                <input
                  id="enlist-security-question"
                  type="text"
                  value={securityQuestionRaw}
                  onChange={(e) => setSecurityQuestionRaw(e.target.value)}
                  onBlur={() => handleBlur('securityQuestion')}
                  placeholder="e.g. Name of my first spaceship?"
                  required
                  maxLength={500}
                  aria-invalid={touched.securityQuestion && !!errors.securityQuestion}
                  aria-describedby={touched.securityQuestion && errors.securityQuestion ? 'enlist-security-question-error' : undefined}
                />
              </div>
              {touched.securityQuestion && errors.securityQuestion && (
                <div id="enlist-security-question-error" className="login-error enlist-error">{errors.securityQuestion}</div>
              )}
            </div>

            <div className="login-field">
              <label htmlFor="enlist-security-answer">Security Answer</label>
              <div className="login-input-wrap">
                <input
                  id="enlist-security-answer"
                  type="password"
                  value={securityAnswerRaw}
                  onChange={(e) => setSecurityAnswerRaw(e.target.value)}
                  onBlur={() => handleBlur('securityAnswer')}
                  placeholder="Enter answer"
                  required
                  maxLength={500}
                  aria-invalid={touched.securityAnswer && !!errors.securityAnswer}
                  aria-describedby={touched.securityAnswer && errors.securityAnswer ? 'enlist-security-answer-error' : undefined}
                />
              </div>
              {touched.securityAnswer && errors.securityAnswer && (
                <div id="enlist-security-answer-error" className="login-error enlist-error">{errors.securityAnswer}</div>
              )}
            </div>
          </div>

          {serverError && <div className="login-error" role="alert">{serverError}</div>}

          <div className="enlist-modal-actions">
            <button className="login-launch-button" type="submit" disabled={isSubmitting}>
              <span>{isSubmitting ? 'Transmitting…' : 'CREATE ACCOUNT'}</span>
            </button>

            <p className="login-enlist-prompt">
              Already enlisted?{' '}
              <button type="button" onClick={onReturnToLogin} className="login-enlist-link" style={{ background: 'none', border: 'none', cursor: 'pointer', font: 'inherit', padding: 0 }}>
                RETURN TO LOGIN
              </button>
            </p>
          </div>
        </form>
      </div>
    </div>
  );
}
