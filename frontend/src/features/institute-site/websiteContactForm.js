/** Organization → Website: defaults and form values for the "Get in Touch" and "Contact Us" sections. */

export const CONTACT_DEFAULTS = {
  getInTouchHeading: "Get in Touch",
  getInTouchDescription: "Have questions about our programs? Our team is here to help you choose the right learning path.",
  getInTouchButtonText: "Talk to Our Team",
  contactHeading: "Contact Us",
  contactDescription: "We'd love to hear from you. Reach out to our team for course information, admissions, and support.",
  contactFormSubmitText: "Send Message",
};

/** The draft's contact fields as form values (defaults filled in so the admin sees what visitors will see). */
export const contactForm = (draft) => ({
  getInTouchEnabled: Boolean(draft.getInTouchEnabled),
  getInTouchHeading: draft.getInTouchHeading ?? CONTACT_DEFAULTS.getInTouchHeading,
  getInTouchDescription: draft.getInTouchDescription ?? CONTACT_DEFAULTS.getInTouchDescription,
  getInTouchMessage: draft.getInTouchMessage ?? "",
  getInTouchButtonText: draft.getInTouchButtonText ?? CONTACT_DEFAULTS.getInTouchButtonText,
  getInTouchButtonAction: draft.getInTouchButtonAction ?? "contact",
  contactEnabled: Boolean(draft.contactEnabled),
  contactHeading: draft.contactHeading ?? CONTACT_DEFAULTS.contactHeading,
  contactDescription: draft.contactDescription ?? CONTACT_DEFAULTS.contactDescription,
  contactPerson: draft.contactPerson ?? "",
  contactPhone: draft.contactPhone ?? "",
  contactEmail: draft.contactEmail ?? "",
  contactAddress: draft.contactAddress ?? "",
  contactCity: draft.contactCity ?? "",
  contactState: draft.contactState ?? "",
  contactCountry: draft.contactCountry ?? "",
  contactMapsUrl: draft.contactMapsUrl ?? "",
  contactWhatsApp: draft.contactWhatsApp ? `+${draft.contactWhatsApp}` : "",
  contactFormEnabled: draft.contactFormEnabled !== false,
  contactFormPhone: draft.contactFormPhone !== false,
  contactFormSubject: draft.contactFormSubject !== false,
  contactFormSubmitText: draft.contactFormSubmitText ?? CONTACT_DEFAULTS.contactFormSubmitText,
});
