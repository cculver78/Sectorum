import React, { useState } from 'react';
import { sectorumApi } from '../api/client';
import { ProtocolCodes } from '../api/protocolCodes';
import type { SecurityQuestionResponse } from '../api/authApi';

interface ForgotPasswordPanelProps {
  onReturnToLogin: () => void;
}

type ForgotStep = 'loginId' | 'securityQuestion' | 'newPassword' | 'success';

export function ForgotPasswordPanel({ onReturnToLogin }: ForgotPasswordPanelProps) {
  const [step, setStep] = useState<ForgotStep>('loginId');
  const [loginId, setLoginId] = useState('');
  const [securityData, setSecurityData] = useState<SecurityQuestionResponse | null>(null);
  const [securityAnswer, setSecurityAnswer] = useState('');
  const [newPassword, setNewPassword] = useState('');
  const [confirmPassword, setConfirmPassword] = useState('');
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState('');
  const [emailSent, setEmailSent] = useState(false);

  const handleLookupLoginId = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!loginId.trim()) return;

    setLoading(true);
    setError('');
    try {
      const result = await sectorumApi.auth.getSeedAndSecurityQuestion(loginId.trim());
      if (!result.found || !result.question) {
        setError('Login ID not found or no security question is set.');
        setLoading(false);
        return;
      }
      setSecurityData(result);
      setStep('securityQuestion');
    } catch {
      setError('Unable to look up this Login ID. Please try again.');
    }
    setLoading(false);
  };

  const handleValidateAnswer = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!securityAnswer.trim()) return;

    setLoading(true);
    setError('');
    try {
      const result = await sectorumApi.auth.validateSecurityAnswer(loginId.trim(), securityAnswer.trim());
      if (result !== ProtocolCodes.SUCCESS) {
        setError('Incorrect answer. Please try again.');
        setLoading(false);
        return;
      }
      setStep('newPassword');
    } catch {
      setError('Unable to validate answer. Please try again.');
    }
    setLoading(false);
  };

  const handleResetPassword = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!newPassword.trim() || !confirmPassword.trim()) return;
    if (newPassword !== confirmPassword) {
      setError('Passwords do not match.');
      return;
    }
    if (newPassword.length < 4) {
      setError('Password must be at least 4 characters.');
      return;
    }
    if (newPassword.length > 100) {
      setError('Password must be at most 100 characters.');
      return;
    }

    setLoading(true);
    setError('');
    try {
      // Send plaintext — backend hashes it
      const result = await sectorumApi.auth.resetForgottenPassword(
        loginId.trim(),
        securityAnswer.trim(),
        newPassword,
      );
      if (result !== ProtocolCodes.SUCCESS) {
        setError('Password reset failed. Please try again from the beginning.');
        setLoading(false);
        return;
      }
      setStep('success');
    } catch {
      setError('Password reset failed. Please try again.');
    }
    setLoading(false);
  };

  const handleRequestEmail = async () => {
    setLoading(true);
    setError('');
    try {
      await sectorumApi.auth.requestPasswordResetEmail(loginId.trim());
      setEmailSent(true);
    } catch {
      setError('Unable to send reset email. Please try again.');
    }
    setLoading(false);
  };

  return (
    <div className="login-overlay" style={{ position: 'fixed', inset: 0, display: 'flex', justifyContent: 'center', alignItems: 'center', background: 'rgba(0,0,0,0.85)', zIndex: 1000 }}>
      <div style={{ maxWidth: 440, width: '100%', padding: '2rem', background: 'rgba(10, 20, 30, 0.95)', border: '1px solid rgba(0, 255, 255, 0.2)', borderRadius: 8 }}>

        {step === 'loginId' && (
          <form onSubmit={handleLookupLoginId}>
            <h2 className="font-mono text-bright" style={{ marginBottom: '0.5rem', fontSize: '1.1rem' }}>
              ACCOUNT RECOVERY
            </h2>
            <p className="font-mono text-muted text-sm" style={{ marginBottom: '1.5rem' }}>
              Enter your Login ID to retrieve your security question.
            </p>

            <div className="login-field" style={{ marginBottom: '1rem' }}>
              <label htmlFor="forgot-login-id" className="font-mono text-muted text-xs">Login ID</label>
              <div className="login-input-wrap">
                <input
                  id="forgot-login-id"
                  value={loginId}
                  onChange={(e) => setLoginId(e.target.value)}
                  placeholder="Enter your Login ID"
                  required
                  autoFocus
                />
              </div>
            </div>

            {error && <div className="login-error" role="alert" style={{ marginBottom: '1rem' }}>{error}</div>}

            <div style={{ display: 'flex', gap: '0.75rem' }}>
              <button className="login-launch-button" type="submit" disabled={loading} style={{ flex: 1 }}>
                <span>{loading ? 'Looking up…' : 'CONTINUE'}</span>
              </button>
              <button type="button" onClick={onReturnToLogin} className="login-launch-button" style={{ flex: 0, padding: '0 1.5rem', background: 'transparent', border: '1px solid rgba(0,255,255,0.2)' }}>
                <span>BACK</span>
              </button>
            </div>
          </form>
        )}

        {step === 'securityQuestion' && securityData && (
          <form onSubmit={handleValidateAnswer}>
            <h2 className="font-mono text-bright" style={{ marginBottom: '0.5rem', fontSize: '1.1rem' }}>
              SECURITY QUESTION
            </h2>
            <p className="font-mono text-bright text-sm" style={{ marginBottom: '0.5rem', padding: '0.75rem', background: 'rgba(0,255,255,0.05)', borderRadius: 4, border: '1px solid rgba(0,255,255,0.1)' }}>
              {securityData.question}
            </p>

            <div className="login-field" style={{ marginBottom: '1rem' }}>
              <label htmlFor="forgot-answer" className="font-mono text-muted text-xs">Your Answer</label>
              <div className="login-input-wrap">
                <input
                  id="forgot-answer"
                  value={securityAnswer}
                  onChange={(e) => setSecurityAnswer(e.target.value)}
                  placeholder="Enter your answer"
                  required
                  autoFocus
                />
              </div>
            </div>

            {error && <div className="login-error" role="alert" style={{ marginBottom: '1rem' }}>{error}</div>}

            <div style={{ display: 'flex', gap: '0.75rem', marginBottom: '1rem' }}>
              <button className="login-launch-button" type="submit" disabled={loading} style={{ flex: 1 }}>
                <span>{loading ? 'Validating…' : 'VERIFY ANSWER'}</span>
              </button>
              <button type="button" onClick={() => { setStep('loginId'); setError(''); }} className="login-launch-button" style={{ flex: 0, padding: '0 1.5rem', background: 'transparent', border: '1px solid rgba(0,255,255,0.2)' }}>
                <span>BACK</span>
              </button>
            </div>

            {securityData.hasEmail && !emailSent && (
              <div style={{ textAlign: 'center', borderTop: '1px solid rgba(0,255,255,0.1)', paddingTop: '1rem' }}>
                <p className="font-mono text-muted text-xs" style={{ marginBottom: '0.5rem' }}>
                  Alternatively, reset via email:
                </p>
                <button
                  type="button"
                  onClick={handleRequestEmail}
                  disabled={loading}
                  className="login-enlist-link"
                  style={{ background: 'none', border: 'none', cursor: 'pointer', font: 'inherit', padding: 0 }}
                >
                  Send password reset email
                </button>
              </div>
            )}

            {emailSent && (
              <div style={{ textAlign: 'center', borderTop: '1px solid rgba(0,255,255,0.1)', paddingTop: '1rem' }}>
                <p className="font-mono text-sm" style={{ color: '#4ade80' }}>
                  If a verified email is on file, a reset link has been sent. Check your inbox.
                </p>
              </div>
            )}
          </form>
        )}

        {step === 'newPassword' && (
          <form onSubmit={handleResetPassword}>
            <h2 className="font-mono text-bright" style={{ marginBottom: '0.5rem', fontSize: '1.1rem' }}>
              SET NEW PASSWORD
            </h2>
            <p className="font-mono text-muted text-sm" style={{ marginBottom: '1.5rem' }}>
              Security question verified. Choose your new password.
            </p>

            <div className="login-field" style={{ marginBottom: '1rem' }}>
              <label htmlFor="forgot-new-pass" className="font-mono text-muted text-xs">New Password</label>
              <div className="login-input-wrap">
                <input
                  id="forgot-new-pass"
                  type="password"
                  value={newPassword}
                  onChange={(e) => setNewPassword(e.target.value)}
                  placeholder="••••••••"
                  required
                  maxLength={100}
                  autoFocus
                />
              </div>
            </div>

            <div className="login-field" style={{ marginBottom: '1rem' }}>
              <label htmlFor="forgot-confirm-pass" className="font-mono text-muted text-xs">Confirm Password</label>
              <div className="login-input-wrap">
                <input
                  id="forgot-confirm-pass"
                  type="password"
                  value={confirmPassword}
                  onChange={(e) => setConfirmPassword(e.target.value)}
                  placeholder="••••••••"
                  required
                  maxLength={100}
                />
              </div>
            </div>

            {error && <div className="login-error" role="alert" style={{ marginBottom: '1rem' }}>{error}</div>}

            <button className="login-launch-button" type="submit" disabled={loading} style={{ width: '100%' }}>
              <span>{loading ? 'Resetting…' : 'RESET PASSWORD'}</span>
            </button>
          </form>
        )}

        {step === 'success' && (
          <div style={{ textAlign: 'center' }}>
            <h2 className="font-mono" style={{ marginBottom: '1rem', fontSize: '1.1rem', color: '#4ade80' }}>
              PASSWORD RESET SUCCESSFUL
            </h2>
            <p className="font-mono text-muted text-sm" style={{ marginBottom: '1.5rem' }}>
              Your password has been changed. You can now log in with your new password.
            </p>
            <button className="login-launch-button" type="button" onClick={onReturnToLogin} style={{ width: '100%' }}>
              <span>RETURN TO LOGIN</span>
            </button>
          </div>
        )}

      </div>
    </div>
  );
}
