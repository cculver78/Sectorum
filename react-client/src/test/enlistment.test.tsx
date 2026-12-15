import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { expect, test, vi, beforeEach } from 'vitest';
import { LoginScreen } from '../components/LoginScreen';
import { sectorumApi } from '../api/client';
import { ProtocolCodes } from '../api/protocolCodes';

const mockSessionState = vi.hoisted(() => ({
  login: vi.fn(),
  loginWithGoogle: vi.fn(),
  error: null,
  status: 'idle',
}));

// Mock API and crypto
vi.mock('../api/client', () => ({
  sectorumApi: {
    createAccount: vi.fn(),
    getServerVersion: vi.fn().mockResolvedValue('1.10.16'),
    auth: {
      getSeedAndSecurityQuestion: vi.fn(),
      validateSecurityAnswer: vi.fn(),
      resetForgottenPassword: vi.fn(),
      requestPasswordResetEmail: vi.fn(),
    },
  },
}));

vi.mock('@react-oauth/google', () => ({
  GoogleLogin: () => <div>Google Login Mock</div>,
}));

vi.mock('../api/crypto', () => ({
  funEncrypt: vi.fn((data, seed) => `mock_fun_${data}_${seed}`),
  hashPassword: vi.fn((pw, seed) => Promise.resolve(`mock_hash_${pw}_${seed}`)),
  funDecrypt: vi.fn((data) => data),
}));

// Mock stores that LoginScreen requires
vi.mock('../state/stores', () => {
  const galaxyState = { status: 'idle', load: vi.fn(), galaxies: [] };
  const activityState = { status: 'idle', load: vi.fn(), activities: [] };

  return {
    useSessionStore: vi.fn((selector) => selector ? selector(mockSessionState) : mockSessionState),
    useGalaxyStore: vi.fn((selector) => selector ? selector(galaxyState) : galaxyState),
    usePublicActivityStore: vi.fn((selector) => selector ? selector(activityState) : activityState),
  };
});

beforeEach(() => {
  vi.clearAllMocks();
  vi.mocked(sectorumApi.auth.getSeedAndSecurityQuestion).mockResolvedValue({
    found: true,
    question: 'What is your first ship?',
    hasEmail: true,
  });
  vi.mocked(sectorumApi.auth.validateSecurityAnswer).mockResolvedValue(ProtocolCodes.SUCCESS);
  vi.mocked(sectorumApi.auth.resetForgottenPassword).mockResolvedValue(ProtocolCodes.SUCCESS);
});

test('provides a direct SWARM link in the login header', async () => {
  render(<LoginScreen />);

  await waitFor(() => expect(screen.getByText(/SERVER 1\.10\.16/)).toBeInTheDocument());
  expect(screen.getByRole('link', { name: /swarm/i })).toHaveAttribute('href', '/swarm/');
});

test('submits a manually entered 29-character punctuated password unchanged', async () => {
  const user = userEvent.setup();
  const password = 'orbit-rail-29!Hecatomb!!-XyZ!';
  render(<LoginScreen />);

  expect(password).toHaveLength(29);
  expect(screen.getByLabelText('Password')).toHaveAttribute('maxLength', '100');
  await user.type(screen.getByLabelText('Login ID'), 'Hecatomb');
  await user.type(screen.getByLabelText('Password'), password);
  await user.click(screen.getByRole('button', { name: /launch/i }));

  await waitFor(() => {
    expect(mockSessionState.login).toHaveBeenCalledWith('Hecatomb', password);
  });
});

test('submits the native password value unchanged when autofill bypasses React events', async () => {
  render(<LoginScreen />);

  const loginIdInput = screen.getByLabelText('Login ID') as HTMLInputElement;
  const passwordInput = screen.getByLabelText('Password') as HTMLInputElement;
  const password = 'orbit-rail-29!Hecatomb!!-XyZ!';

  expect(password).toHaveLength(29);
  // Simulate a password manager setting the visible control without firing
  // React's onChange handler.
  loginIdInput.value = 'Hecatomb';
  passwordInput.value = password;
  fireEvent.submit(passwordInput.closest('form')!);

  await waitFor(() => {
    expect(mockSessionState.login).toHaveBeenCalledWith('Hecatomb', password);
  });
});

test('transitions to EnlistScreen and back to LoginScreen', async () => {
  const user = userEvent.setup();
  render(<LoginScreen />);
  
  // Click Enlist
  await user.click(screen.getByRole('button', { name: /enlist now/i }));
  
  // EnlistScreen should be visible
  expect(screen.getByText('NEW COMMANDER ENLISTMENT')).toBeInTheDocument();
  
  // Click Return to Login
  await user.click(screen.getByRole('button', { name: /return to login/i }));
  
  // LoginScreen should be visible again
  expect(screen.getByText('Commander Access')).toBeInTheDocument();
});

test('shows validation errors for invalid lengths and mismatches', async () => {
  const user = userEvent.setup();
  render(<LoginScreen />);
  
  await user.click(screen.getByRole('button', { name: /enlist now/i }));
  
  // Fill invalid values
  await user.type(screen.getByLabelText('Login ID'), 'ab'); // too short after normalization if space included, let's type short
  await user.type(screen.getByLabelText('Password'), 'short'); // < 8
  await user.type(screen.getByLabelText('Confirm Password'), 'different'); // mismatch
  await user.type(screen.getByLabelText('Security Question'), 'short q'); // < 10
  await user.type(screen.getByLabelText('Security Answer'), 'a'); // < 3
  await user.type(screen.getByLabelText('Email'), 'not-an-email'); // invalid shape
  
  // Submit
  await user.click(screen.getByRole('button', { name: /create account/i }));
  
  expect(await screen.findByText('Login ID must be at least 3 characters.')).toBeInTheDocument();
  expect(screen.getByText('Password must be at least 8 characters.')).toBeInTheDocument();
  expect(screen.getByText('Passwords do not match.')).toBeInTheDocument();
  expect(screen.getByText('Security question must be at least 10 characters.')).toBeInTheDocument();
  expect(screen.getByText('Security answer must be at least 3 characters.')).toBeInTheDocument();
  expect(screen.getByText('Enter a valid email address.')).toBeInTheDocument();
  
  expect(sectorumApi.createAccount).not.toHaveBeenCalled();
});

test('normalizes fields exactly as legacy behavior dictates and preserves passwords exactly', async () => {
  const user = userEvent.setup();
  render(<LoginScreen />);
  
  await user.click(screen.getByRole('button', { name: /enlist now/i }));
  
  // Login ID should be lowercased and stripped of non-alphanumeric
  await user.type(screen.getByLabelText('Login ID'), 'Test !! 123'); // normalizes to 'test123'
  // Password should be preserved exactly with spaces if any (though legacy trimmed it, we trim it as per plan)
  // Plan: "password is trimmed... preserve exact behavior to remain 100% compatible" -> so we trim.
  await user.type(screen.getByLabelText('Password'), '  ValidP@ssword!  ');
  await user.type(screen.getByLabelText('Confirm Password'), '  ValidP@ssword!  ');
  
  // Security Question trimmed
  await user.type(screen.getByLabelText('Security Question'), '  What is my first ship?  ');
  // Security Answer trimmed and lowercased
  await user.type(screen.getByLabelText('Security Answer'), '  MyAnswEr!!  ');
  
  // Email trimmed and lowercased
  await user.type(screen.getByLabelText('Email'), '  TEST@Example.com  ');
  
  vi.mocked(sectorumApi.createAccount).mockResolvedValue(ProtocolCodes.VERIFICATION_EMAIL_SENT);
  
  await user.click(screen.getByRole('button', { name: /create account/i }));
  
  await waitFor(() => {
    expect(sectorumApi.createAccount).toHaveBeenCalledTimes(1);
  });
  
  const expectedLoginId = 'test123';
  const expectedPassword = 'ValidP@ssword!';
  const expectedSq = 'What is my first ship?';
  const expectedSa = 'myanswer!!';
  const expectedEmail = 'test@example.com';
  
  const calledArgs = vi.mocked(sectorumApi.createAccount).mock.calls[0];
  
  expect(calledArgs[0]).toBe(expectedLoginId);
  expect(calledArgs[4]).toBe(expectedEmail);
  
  // Verify crypto inputs
  expect(calledArgs[1]).toBe(expectedPassword);
  expect(calledArgs[2]).toBe(expectedSq);
  expect(calledArgs[3]).toBe(expectedSa);
});

test('uses a compact security question hint', async () => {
  const user = userEvent.setup();
  render(<LoginScreen />);

  await user.click(screen.getByRole('button', { name: /enlist now/i }));

  expect(screen.getByLabelText('Security Question')).toHaveAttribute(
    'placeholder',
    'e.g. Name of my first spaceship?',
  );
});

test('caps account creation and password recovery fields at 100 characters', async () => {
  const user = userEvent.setup();
  render(<LoginScreen />);

  await user.click(screen.getByRole('button', { name: /enlist now/i }));
  expect(screen.getByLabelText('Password')).toHaveAttribute('maxLength', '100');
  expect(screen.getByLabelText('Confirm Password')).toHaveAttribute('maxLength', '100');

  await user.click(screen.getByRole('button', { name: /return to login/i }));
  await user.click(screen.getByRole('button', { name: /forgot password/i }));
  await user.type(screen.getByLabelText('Login ID'), 'Hecatomb');
  await user.click(screen.getByRole('button', { name: /continue/i }));
  await user.type(await screen.findByLabelText('Your Answer'), 'answer');
  await user.click(screen.getByRole('button', { name: /verify answer/i }));

  expect(await screen.findByLabelText('New Password')).toHaveAttribute('maxLength', '100');
  expect(screen.getByLabelText('Confirm Password')).toHaveAttribute('maxLength', '100');
});

test('duplicate submissions call createAccount only once while busy', async () => {
  const user = userEvent.setup();
  render(<LoginScreen />);
  
  await user.click(screen.getByRole('button', { name: /enlist now/i }));
  
  await user.type(screen.getByLabelText('Login ID'), 'validlogin');
  await user.type(screen.getByLabelText('Password'), 'validpassword');
  await user.type(screen.getByLabelText('Confirm Password'), 'validpassword');
  await user.type(screen.getByLabelText('Security Question'), 'valid security question');
  await user.type(screen.getByLabelText('Security Answer'), 'valid answer');
  await user.type(screen.getByLabelText('Email'), 'valid@example.com');
  
  let resolveApi: (value: string) => void;
  vi.mocked(sectorumApi.createAccount).mockReturnValue(new Promise((resolve) => {
    resolveApi = resolve;
  }));
  
  const submitButton = screen.getByRole('button', { name: /create account/i });
  
  // Click multiple times
  await user.click(submitButton);
  await user.click(submitButton);
  await user.click(submitButton);
  
  expect(sectorumApi.createAccount).toHaveBeenCalledTimes(1);
  expect(submitButton).toBeDisabled();
  
  // Resolve the request
  resolveApi!(ProtocolCodes.VERIFICATION_EMAIL_SENT);
  
  // Should transition to success screen
  await screen.findByText('ACCOUNT CREATED');
});

test('verification success transitions to success view without auto-login', async () => {
  const user = userEvent.setup();
  render(<LoginScreen />);
  
  await user.click(screen.getByRole('button', { name: /enlist now/i }));
  
  await user.type(screen.getByLabelText('Login ID'), 'validlogin');
  await user.type(screen.getByLabelText('Password'), 'validpassword');
  await user.type(screen.getByLabelText('Confirm Password'), 'validpassword');
  await user.type(screen.getByLabelText('Security Question'), 'valid security question');
  await user.type(screen.getByLabelText('Security Answer'), 'valid answer');
  await user.type(screen.getByLabelText('Email'), 'testUser123@example.com');
  
  vi.mocked(sectorumApi.createAccount).mockResolvedValue(ProtocolCodes.VERIFICATION_EMAIL_SENT);
  
  await user.click(screen.getByRole('button', { name: /create account/i }));
  
  // Wait for success screen
  await screen.findByText('ACCOUNT CREATED');
  
  // Should show normalized email
  expect(screen.getByText('testuser123@example.com')).toBeInTheDocument();
  expect(screen.getByText(/verify your email before signing in/i)).toBeInTheDocument();
  
  // Return to login should work
  await user.click(screen.getByRole('button', { name: /return to login/i }));
  expect(screen.getByText('Commander Access')).toBeInTheDocument();
});
