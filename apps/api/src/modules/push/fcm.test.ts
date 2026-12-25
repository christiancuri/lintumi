import { generateKeyPairSync } from "node:crypto";

import { describe, expect, it, vi } from "vitest";

import { FcmSender } from "./fcm.ts";

const { privateKey } = generateKeyPairSync("rsa", {
  modulusLength: 2048,
  privateKeyEncoding: { type: "pkcs8", format: "pem" },
  publicKeyEncoding: { type: "spki", format: "pem" },
});
const account = {
  project_id: "test-project",
  client_email: "push@test-project.iam.gserviceaccount.com",
  private_key: privateKey,
};

function sender(answer: () => Response) {
  const fetchMock = vi.fn<typeof fetch>(async (url) =>
    url === "https://oauth2.googleapis.com/token"
      ? Response.json({ access_token: "google-token", expires_in: 3600 })
      : answer(),
  );
  return { fcm: new FcmSender(account, fetchMock), fetchMock };
}

describe("FcmSender", () => {
  it("sends a high-priority data message with no content", async () => {
    const { fcm, fetchMock } = sender(() => Response.json({}));
    expect(await fcm.wake("device-token", "now")).toBe("sent");
    const [url, init] = fetchMock.mock.calls[1] ?? [];
    expect(url).toBe(
      "https://fcm.googleapis.com/v1/projects/test-project/messages:send",
    );
    expect(init?.headers).toMatchObject({
      authorization: "Bearer google-token",
    });
    expect(JSON.parse(init?.body as string)).toEqual({
      message: {
        token: "device-token",
        data: { type: "wake" },
        android: {
          priority: "HIGH",
          collapse_key: "wake-now",
          ttl: "86400s",
        },
      },
    });
  });

  it("does not hurry the phone for what can wait", async () => {
    const { fcm, fetchMock } = sender(() => Response.json({}));
    await fcm.wake("device-token", "soon");
    const body = JSON.parse(fetchMock.mock.calls[1]?.[1]?.body as string);
    expect(body.message.android).toMatchObject({
      priority: "NORMAL",
      collapse_key: "wake-soon",
    });
  });

  it("reuses the access token", async () => {
    const { fcm, fetchMock } = sender(() => Response.json({}));
    await fcm.wake("a", "now");
    await fcm.wake("b", "now");
    expect(fetchMock).toHaveBeenCalledTimes(3);
  });

  it("tells a dead token from other failures", async () => {
    const dead = sender(() =>
      Response.json(
        { error: { details: [{ errorCode: "UNREGISTERED" }] } },
        { status: 404 },
      ),
    );
    expect(await dead.fcm.wake("a", "now")).toBe("unregistered");
    const down = sender(() => new Response("oops", { status: 503 }));
    expect(await down.fcm.wake("a", "now")).toBe("failed");
  });
});
