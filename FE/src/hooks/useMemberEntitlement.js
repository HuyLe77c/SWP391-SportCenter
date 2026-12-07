import { useEffect, useState } from 'react';
import { plansApi } from '@/api';
import { ENV } from '@/config/env';

export function useMemberEntitlement(memberId, benefitType, membershipSnapshot) {
  const [result, setResult] = useState(null);

  useEffect(() => {
    if (ENV.USE_MOCK || !memberId) return;
    const controller = new AbortController();
    plansApi.getEntitlement(memberId, benefitType, controller.signal).then(
      (data) => {
        if (!controller.signal.aborted) {
          setResult({ memberId, benefitType, membershipSnapshot, data });
        }
      },
      (error) => {
        if (!controller.signal.aborted) {
          setResult({ memberId, benefitType, membershipSnapshot, error: error.message });
        }
      },
    );
    return () => controller.abort();
  }, [memberId, benefitType, membershipSnapshot]);

  if (ENV.USE_MOCK || !memberId) return {};
  if (result?.memberId !== memberId || result.benefitType !== benefitType ||
      result.membershipSnapshot !== membershipSnapshot) return { loading: true };
  return result;
}
