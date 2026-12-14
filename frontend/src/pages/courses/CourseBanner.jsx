import { useState } from "react";
import { ImageOff } from "lucide-react";
import CourseTechIcon from "@/shared/components/course/CourseTechIcon";
import { bannerFit, coursePosterUrl } from "./coursePosterUtils";

/**
 * The course's own banner (the poster uploaded from Edit Course, stored as
 * Course.PosterUrl). Shows a placeholder when the course has none or the
 * image cannot be loaded.
 */
export default function CourseBanner({ url, name = "Course", className = "" }) {
  const src = coursePosterUrl(url);
  const [image, setImage] = useState({ src: "", status: "loading", fit: "cover" });
  // A new URL (banner replaced, or another course opened) starts fresh.
  const current = image.src === src ? image : { src, status: "loading", fit: "cover" };
  const showImage = Boolean(src) && current.status !== "error";

  return (
    <figure
      className={`ocd-banner ${className}`}
      data-state={showImage ? current.status : "placeholder"}
      data-fit={showImage ? current.fit : undefined}
    >
      {showImage ? (
        <>
          {current.status === "loaded" && current.fit === "contain" && (
            <img src={src} alt="" aria-hidden="true" className="ocd-banner__backdrop" draggable={false} />
          )}
          <img
            key={src}
            src={src}
            alt={`${name} course banner`}
            decoding="async"
            draggable={false}
            className={`ocd-banner__img ocd-banner__img--${current.fit}`}
            onLoad={(event) => {
              const { naturalWidth, naturalHeight } = event.currentTarget;
              setImage({ src, status: "loaded", fit: bannerFit(naturalWidth, naturalHeight) });
            }}
            onError={() => setImage({ src, status: "error", fit: "cover" })}
          />
        </>
      ) : (
        <div className="ocd-banner__placeholder">
          <CourseTechIcon name={name} size="md" />
          <div>
            <strong>{name}</strong>
            <span>
              {src ? <ImageOff aria-hidden="true" /> : null}
              {src ? "Banner could not be loaded" : "No course banner yet"}
            </span>
          </div>
        </div>
      )}
    </figure>
  );
}
