const isIpAddressOrLocalhost = (hostname) => {
  return hostname === "localhost"
    || hostname.includes(":")
    || /^\d{1,3}(\.\d{1,3}){3}$/.test(hostname);
};

// Parse pasted service URIs without treating a reverse proxy's 80/443 as the
// application port.
export function parseConnectionUri(value) {
  const input = String(value ?? "").trim();

  if (!input || !/^(https?:)?\/\//i.test(input)) {
    return { hostname: input };
  }

  try {
    const uri = new URL(input, "http://localhost");
    const hostname = uri.hostname.replace(/^\[|\]$/g, "");
    const authority = input
      .replace(/^(https?:)?\/\//i, "")
      .split(/[/?#]/, 1)[0];
    const explicitPort = uri.port || authority.match(/:(\d+)$/)?.[1];

    if (!explicitPort) return { hostname };

    const isReverseProxyPort = !isIpAddressOrLocalhost(hostname)
      && (explicitPort === "80" || explicitPort === "443");

    return {
      hostname,
      ...(isReverseProxyPort ? {} : { port: explicitPort }),
    };
  } catch {
    return { hostname: input };
  }
}
