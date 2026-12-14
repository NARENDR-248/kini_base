import { useEffect, useState } from "react";
import { platformInfoApi } from "@shared/services/operationsApi";

/** The support email from Platform Settings, or "" when none has been set (never a made-up one). */
export default function useSupportEmail() {
  const [email, setEmail] = useState("");
  useEffect(() => {
    let alive = true;
    platformInfoApi.info().then((i) => { if (alive && i?.supportEmail) setEmail(i.supportEmail); }, () => {});
    return () => { alive = false; };
  }, []);
  return email;
}
