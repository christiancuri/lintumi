import { BlockList, isIP } from "node:net";

/**
 * Behind a proxy, only the immediate peer is trusted, and only when it is on a
 * private or loopback network. The proxy must replace X-Forwarded-For with the
 * one client address it knows: entries a client sends itself are never used.
 */

const privateNetworks = new BlockList();
for (const [net, prefix] of [
  ["10.0.0.0", 8],
  ["172.16.0.0", 12],
  ["192.168.0.0", 16],
  ["127.0.0.0", 8],
] as const) {
  privateNetworks.addSubnet(net, prefix, "ipv4");
}
privateNetworks.addAddress("::1", "ipv6");
privateNetworks.addSubnet("fc00::", 7, "ipv6");

export function isPrivateNetworkAddress(address: string): boolean {
  const unmapped = address
    .toLowerCase()
    .replace(/^::ffff:(?=\d+\.\d+\.\d+\.\d+$)/, "");
  const family = isIP(unmapped);
  if (family === 4) return privateNetworks.check(unmapped, "ipv4");
  if (family === 6) return privateNetworks.check(unmapped, "ipv6");
  return false;
}

export type TrustProxyFn = (address: string, hop: number) => boolean;

export function trustProxySetting(trustProxy: boolean): TrustProxyFn | false {
  if (!trustProxy) return false;
  return (address, hop) => hop === 0 && isPrivateNetworkAddress(address);
}
