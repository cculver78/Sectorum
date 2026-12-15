import { SectorumApi } from './client';
import { TW_SEPARATOR } from './protocol';

export interface SecurityQuestionResponse {
  question: string;
  hasEmail: boolean;
  found: boolean;
}

export class AuthApi {
  constructor(private readonly api: SectorumApi) {}

  /**
   * Step 1: Look up security question and email status for a login ID.
   * Returns empty if loginID not found (note: this is enumerable).
   */
  async getSeedAndSecurityQuestion(loginId: string): Promise<SecurityQuestionResponse> {
    const raw = await this.api.command(
      'getseedandsecurityquestionforloginid',
      [loginId],
    );

    if (!raw || raw.trim() === '') {
      return { question: '', hasEmail: false, found: false };
    }

    const parts = raw.split(TW_SEPARATOR);
    return {
      question: parts[0] ?? '',
      hasEmail: parts[1] === '1',
      found: true,
    };
  }

  /**
   * Step 2: Validate the security question answer.
   */
  async validateSecurityAnswer(loginId: string, answer: string): Promise<string> {
    return this.api.command(
      'validatesecurityquestionresponseforloginid',
      [loginId, answer],
    );
  }

  /**
   * Step 3: Reset the forgotten password. Sends plaintext — backend hashes it.
   */
  async resetForgottenPassword(
    loginId: string,
    securityAnswer: string,
    newPassword: string,
  ): Promise<string> {
    return this.api.command(
      'resetforgottenpassword',
      [loginId, securityAnswer, newPassword],
    );
  }

  /**
   * Request a password reset email (if email is verified on the account).
   * Backend always returns SUCCESS to prevent enumeration.
   */
  async requestPasswordResetEmail(loginId: string): Promise<string> {
    return this.api.command(
      'requestpasswordresetemail',
      [loginId],
    );
  }
}
