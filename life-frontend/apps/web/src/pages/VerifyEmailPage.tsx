import { useState } from 'react';
import { Navigate, useNavigate, useSearchParams } from 'react-router-dom';
import { translate, useAuthForm, validateVerifyForm } from '@life/core';
import { ModulAuthForm } from '@life/ui';
import { authService } from '../services/auth/auth';

const send = (values: { email: string; code: string }) =>
  authService.verifyEmail(values.email, values.code);

const validateResend = () => ({});
const sendResend = (values: { email: string }) => authService.resendVerificationCode(values.email);

export default function VerifyEmailPage() {
  const navigate = useNavigate();
  const email = useSearchParams()[0].get('email') ?? '';
  const [code, setCode] = useState('');
  const { errors, serverErrors, submitting, done, submit } = useAuthForm({
    validate: validateVerifyForm,
    send,
  });
  const resend = useAuthForm({ validate: validateResend, send: sendResend });

  if (!email) return <Navigate to="/login" replace />;

  const resendMessage = resend.submitting
    ? translate('auth.verify.resending')
    : (resend.serverErrors[0] ??
      translate(resend.done ? 'auth.verify.resent' : 'auth.verify.noCode'));

  return (
    <ModulAuthForm
      brand={{ name: translate('auth.brandName'), tagline: translate('auth.verify.tagline') }}
      title={translate('auth.verify.title')}
      subtitle={done ? undefined : translate('auth.verify.subtitle').replace('{email}', email)}
      fields={[
        {
          name: 'code',
          label: translate('auth.verify.code'),
          value: code,
          onChangeText: setCode,
          error: errors.code ? translate(errors.code) : undefined,
          maxLength: 6,
          autoComplete: 'one-time-code',
        },
      ]}
      serverError={serverErrors[0]}
      links={[
        {
          text: resendMessage,
          actionLabel: translate('auth.verify.resend'),
          onAction: () => void resend.submit({ email }),
        },
      ]}
      submitLabel={translate('auth.verify.submit')}
      submitting={submitting}
      onSubmit={() => void submit({ email, code })}
      result={
        done
          ? {
              message: translate('auth.verify.success'),
              actionLabel: translate('user.login'),
              onAction: () => navigate('/login', { replace: true }),
            }
          : undefined
      }
    />
  );
}
