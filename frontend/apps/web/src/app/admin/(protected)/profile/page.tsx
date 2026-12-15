import type { Metadata } from "next";

import {
  ProfileEditor,
  loadAdminProfile,
  requireAdminSession,
  type AdminProfileResponse,
  type AdminProfileValues,
} from "@/_pages/admin";

import { saveProfileAction } from "../../actions";

export const dynamic = "force-dynamic";

export const metadata: Metadata = { title: "Профиль — админка MySite" };

const emptyValues: AdminProfileValues = { ru: { headline: "", about: "" }, en: null };

function toValues(profile: AdminProfileResponse): AdminProfileValues {
  const ru = profile.translations.ru;
  const en = profile.translations.en;

  return {
    ru: { headline: ru?.headline ?? "", about: ru?.about ?? "" },
    en: en ? { headline: en.headline, about: en.about } : null,
  };
}

export default async function AdminProfilePage() {
  const token = await requireAdminSession("/admin/profile");
  const profile = await loadAdminProfile(token, "/admin/profile");

  return (
    <div>
      <h1 className="text-2xl font-semibold tracking-tight">Профиль</h1>
      <p className="mt-2 text-sm text-muted-foreground">
        Заголовок и текст «обо мне» на русском и, по желанию, на английском. Русский текст обязателен.
      </p>
      <ProfileEditor
        initialProfile={profile ? toValues(profile) : emptyValues}
        isNew={profile === null}
        saveAction={saveProfileAction}
      />
    </div>
  );
}
