// Gives the password of the database account moisson_app to a computer, once an employee signed in with Microsoft on it.
// The caller sends the same Microsoft token as to the API. It must be valid, come from Moisson Montréal and belong to an
// active account of the application. Supabase runs this function: see docs/hosting/deployment.md.
import { createRemoteJWKSet, errors, jwtVerify } from "npm:jose@6";
import postgres from "npm:postgres@3";

// Same public identifiers as in the settings of the API.
const tenant = "e044b870-92ef-4827-b053-ed04a8fb5304";
const audience = "c5f09751-5359-4c03-84ed-2547220dbd32";
const issuer = `https://login.microsoftonline.com/${tenant}/v2.0`;

// The tests replace the keys of Microsoft with their own.
const keys = createRemoteJWKSet(
  new URL(Deno.env.get("ENTRA_KEYS_URL") ?? `https://login.microsoftonline.com/${tenant}/discovery/v2.0/keys`),
);
const sql = postgres(Deno.env.get("SUPABASE_DB_URL")!, { max: 1, idle_timeout: 20, prepare: false });

const answer = (status: number, body: object) =>
  Response.json(body, { status, headers: { "Cache-Control": "no-store" } });

Deno.serve(async (request) => {
  if (request.method !== "POST") return answer(405, { error: "Use POST." });

  try {
    const token = request.headers.get("Authorization")?.match(/^Bearer (.+)$/)?.[1] ?? "";
    const { payload } = await jwtVerify(token, keys, {
      issuer,
      audience,
      algorithms: ["RS256"],
      requiredClaims: ["exp", "oid", "scp"],
    });
    if (payload.tid !== tenant || !String(payload.scp).split(" ").includes("access_as_user")) {
      return answer(401, { error: "The token is not for this application." });
    }

    // Same rule as the API: the linked account, or the one added with this email that nobody uses yet.
    const objectId = String(payload.oid);
    const email = String(payload.email ?? payload.preferred_username ?? "").toLowerCase();
    const [account] = await sql`
      SELECT is_active FROM public.users
      WHERE entra_object_id::text = ${objectId} OR (entra_object_id IS NULL AND email = ${email})
      ORDER BY entra_object_id NULLS LAST LIMIT 1`;
    if (!account?.is_active) return answer(403, { error: "This employee has no active account." });

    const [saved] = await sql`SELECT password FROM moisson_private.computer_password`;
    if (!saved) return answer(503, { error: "The password was not created yet." });

    console.log(`Password given to the computer of the employee ${objectId}.`);
    return answer(200, { password: saved.password });
  } catch (error) {
    if (error instanceof errors.JOSEError && !(error instanceof errors.JWKSTimeout)) {
      return answer(401, { error: "The token is not valid." });
    }
    console.error(error);
    return answer(500, { error: "The password cannot be read." });
  }
});
