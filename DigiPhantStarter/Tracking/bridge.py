"""DigiPhant camera -> local Unity UDP bridge. Run with --help for setup options."""
import argparse
from collections import Counter, deque
from concurrent.futures import ThreadPoolExecutor
from contextlib import ExitStack
import errno
import itertools
import json
import math
from pathlib import Path
import socket
from statistics import median
import time

MAX_PLAYERS = 3
# This version reads large movements (raised arms, leans) from the body model. The hand model is not
# loaded, which leaves every camera frame to the body model. Set True to also accept an OK sign.
READ_HANDS = False

FEATURES = ('LeftHandHeight', 'RightHandHeight', 'LeftFootLift', 'RightFootLift', 'Lean', 'ArmSpread')
MODEL_URL = 'https://storage.googleapis.com/mediapipe-models/pose_landmarker/pose_landmarker_full/float16/latest/pose_landmarker_full.task'


def extract_features(landmarks, upper_body_only=False):
    """Body-relative image measurements; Unity subtracts the calibrated neutral pose."""
    def xy(i):
        p = landmarks[i]
        return p.x, p.y
    def quality(indices):
        return min(min(landmarks[i].visibility, landmarks[i].presence) for i in indices)
    if upper_body_only:
        ls, rs = xy(11), xy(12)
        shoulder = ((ls[0] + rs[0]) / 2, (ls[1] + rs[1]) / 2)
        scale = max(math.dist(ls, rs), .03)
        left = (shoulder[1] - xy(15)[1]) / scale
        right = (shoulder[1] - xy(16)[1]) / scale
        # Shoulder tilt replaces hip-relative lean; leg channels use hand heights.
        raw = [left, right, left, right, (ls[1] - rs[1]) / scale,
               abs(xy(15)[0] - xy(16)[0]) / (2 * scale)]
        groups = [[11, 12, 15], [11, 12, 16], [11, 12, 15],
                  [11, 12, 16], [11, 12], [11, 12, 15, 16]]
        return shoulder, [max(-3, min(3, v)) for v in raw], [quality(g) for g in groups]
    ls, rs, lh, rh = (xy(i) for i in (11, 12, 23, 24))
    shoulder = ((ls[0] + rs[0]) / 2, (ls[1] + rs[1]) / 2)
    hip = ((lh[0] + rh[0]) / 2, (lh[1] + rh[1]) / 2)
    scale = max(math.dist(shoulder, hip), .03)
    base = [11, 12, 23, 24]
    groups = [base + [15], base + [16], base + [27], base + [28], base, base + [15, 16]]
    raw = [(shoulder[1] - xy(15)[1]) / scale,
           (shoulder[1] - xy(16)[1]) / scale,
           (hip[1] - xy(27)[1]) / scale,
           (hip[1] - xy(28)[1]) / scale,
           (shoulder[0] - hip[0]) / scale,
           abs(xy(15)[0] - xy(16)[0]) / (2 * scale)]
    return hip, [max(-3, min(3, v)) for v in raw], [quality(g) for g in groups]


class Joint:
    """One pose landmark in full-frame coordinates."""
    __slots__ = ('x', 'y', 'z', 'visibility', 'presence')

    def __init__(self, x, y, z=0., visibility=0., presence=0.):
        self.x, self.y, self.z, self.visibility, self.presence = x, y, z, visibility, presence


def shoulder_line(pose, tall=0.):
    """Shoulder centre x, body size as a shoulder width, and how surely both shoulders were seen.

    tall is the frame's height / width. Given it, a player who turns sideways keeps their size:
    the drop from nose to shoulders stands in for the foreshortened shoulder line.
    """
    left, right, nose = pose[11], pose[12], pose[0]
    quality = min(left.visibility or 0, left.presence or 0, right.visibility or 0, right.presence or 0)
    width = max(abs(left.x - right.x), .02)
    if tall and min(nose.visibility or 0, nose.presence or 0) >= .5:
        width = max(width, 1.6 * ((left.y + right.y) / 2 - nose.y) * tall)
    return (left.x + right.x) / 2, width, quality


# Slices of the frame, as fractions of its width, searched one per camera frame for people not yet followed.
SCAN_SLICES = ((0, 1), (0, .42), (.29, .71), (.58, 1), (.145, .565), (.435, .855))


class PeopleFinder:
    """Follow each player inside their own slice of the camera frame.

    The pose model finds one prominent person per image well, and several small people
    sitting side by side badly. So a scan looks through the frame one slice at a time,
    and every person it finds gets a follower that only ever sees the slice around them.
    """
    def __init__(self, followers, scan, wanted=MAX_PLAYERS):
        """followers: one `detect(rgb_slice, timestamp_ms) -> poses` per player.
        scan: `detect(rgb_slice) -> poses`. Poses are landmark lists in slice coordinates."""
        self.spare = list(followers)
        self.scan = scan
        self.wanted = wanted
        self.people = []
        self.cycle = self.next_slice = 0

    @staticmethod
    def _in_frame(pose, a, b):
        span = b - a
        return [Joint(a + p.x * span, p.y, (p.z or 0) * span, p.visibility or 0, p.presence or 0) for p in pose]

    @staticmethod
    def _slice(person, left, right):
        """Room for the arms on both sides, stopping at the neighbours' centres."""
        half = min(max(2.2 * person['width'], .12), .5)
        a = max(0., person['x'] - half, left if left is not None else 0.)
        b = min(1., person['x'] + half, right if right is not None else 1.)
        old = person['slice']
        # A steady slice keeps the model's frame-to-frame tracking; move it only for a real shift.
        if old and max(abs(old[0] - a), abs(old[1] - b)) <= .15 * (old[1] - old[0]):
            return old
        return a, b

    def _drop(self, person):
        self.people.remove(person)
        self.spare.append(person['detect'])

    def update(self, rgb, timestamp):
        """Poses seen in this frame, in full-frame coordinates, ordered left to right."""
        columns = rgb.shape[1]
        tall = rgb.shape[0] / columns
        now = timestamp / 1000
        self.people.sort(key=lambda p: p['x'])
        centres = [p['x'] for p in self.people]
        for i, person in enumerate(self.people):
            a, b = person['slice'] = self._slice(
                person, centres[i - 1] if i else None, centres[i + 1] if i + 1 < len(centres) else None)
            person['pose'] = None
            nearest = None
            for pose in person['detect'](rgb[:, round(a * columns):round(b * columns)], timestamp):
                pose = self._in_frame(pose, a, b)
                x, width, quality = shoulder_line(pose, tall)
                moved = abs(x - person['x'])
                # Never report a neighbour who leaned into this slice as this player.
                if (quality >= .35 and moved <= max(person['width'], .05)
                        and all(moved < abs(x - c) for j, c in enumerate(centres) if j != i)
                        and (nearest is None or moved < nearest[0])):
                    nearest = moved, x, width, pose
            if nearest:
                _, person['x'], width, person['pose'] = nearest
                person['width'] = .7 * person['width'] + .3 * width
                person['seen'] = now
        for person in list(self.people):
            if now - person['seen'] > 1.:
                self._drop(person)
        # Two followers on one body: keep the one that has followed it longer.
        for person in sorted(self.people, key=lambda p: p['born']):
            if person in self.people:
                for other in list(self.people):
                    if (other is not person and other['born'] >= person['born']
                            and abs(other['x'] - person['x']) < .5 * max(other['width'], person['width'])):
                        self._drop(other)
        # Players sit side by side, so a body half their size is someone in the background.
        nearest_width = max((p['width'] for p in self.people), default=0)
        for person in list(self.people):
            if person['width'] < .4 * nearest_width:
                self._drop(person)
        while len(self.people) > self.wanted:
            self._drop(min(self.people, key=lambda p: p['width']))

        self.cycle += 1
        if len(self.people) < self.wanted or self.cycle % 8 == 0:
            a, b = SCAN_SLICES[self.next_slice % len(SCAN_SLICES)]
            self.next_slice += 1
            start = round(a * columns)
            view = rgb[:, start:round(b * columns)]
            if self.people:
                # Cover the players already followed, so whoever sits between them stands out.
                view = view.copy()
                for p in self.people:
                    view[:, max(0, round((p['x'] - .55 * p['width']) * columns) - start):
                         max(0, round((p['x'] + .55 * p['width']) * columns) - start)] = 127
            for pose in self.scan(view):
                pose = self._in_frame(pose, a, b)
                x, width, quality = shoulder_line(pose, tall)
                edge = max(.04, .6 * width)
                # Someone cut by the slice edge is whole in a neighbouring slice.
                if (quality < .5 or width < .4 * nearest_width
                        or (a > 0 and x - a < edge) or (b < 1 and b - x < edge)):
                    continue
                if any(abs(x - p['x']) < max(.6 * max(width, p['width']), .04) for p in self.people):
                    continue
                if len(self.people) >= self.wanted:
                    # Seats are taken: only someone clearly nearer the camera replaces the farthest person.
                    farthest = min(self.people, key=lambda p: p['width'])
                    if width < 1.35 * farthest['width']:
                        continue
                    self._drop(farthest)
                self.people.append(dict(x=x, width=width, slice=None, detect=self.spare.pop(),
                                        seen=now, born=now, pose=pose))
        return [p['pose'] for p in sorted(self.people, key=lambda p: p['x']) if p['pose'] is not None]


class SeatClaims:
    """Three seats across the mirrored preview: left third P3 giraffe, middle P1 elephant, right third P2 giraffe.

    A seat is claimed in either of two ways: the person standing in it raises both arms and holds them up for
    HOLD seconds (each seat on its own, so the three need not be seen together), or the three seats have one person
    each, steadily, for AUTO seconds. A claimed seat is kept for the session, following the rules worked out for Diva:
    each role goes to the body nearest its home spot (where it was claimed), so the player in their own spot always
    wins it back; a player who drifts is still followed; a missing player's role comes back at once to someone near
    the home spot, and after RETURN seconds to someone anywhere in that seat; nobody in another seat ever gets it.
    """
    HOLD = 1.0
    AUTO = 3.0
    RETURN = 1.0
    GRACE = .3              # a raised-arms hold survives this long a dropout
    NEAR = .16              # how close to the home spot, or to the last seen place, keeps a role
    ROLE_OF_THIRD = (3, 1, 2)

    def __init__(self):
        self.centers = {}           # role -> last seen centre (frame coordinates)
        self.home = {}              # role -> where it was claimed (frame coordinates)
        self.missing_since = {}
        self.holds = {}             # role -> [started, last seen holding]
        self.full_since = None
        self.progress = [0., 0., 0.]  # per role P1..P3, 0..1 toward a claim
        self.request_done = 0       # wave-binding fields, for packets shared with RideRoles
        self.wave_progress = 0
        self.wave_wrist_visible = self.wave_conflict = False

    @classmethod
    def seat(cls, x, mirrored):
        """The seat a lone body is in by thirds of the preview (used for labels in the preview)."""
        preview = 1 - x if mirrored else x
        return cls.ROLE_OF_THIRD[min(2, max(0, int(preview * 3)))]

    def seats_for(self, centers, mirrored):
        """The seat of every body this frame.

        Exactly three bodies, with every unlocked seat to fill: left to right, however close together they stand
        (as in Diva). Otherwise each body is in the seat whose spot is nearest: a locked player's home spot, or the
        middle of that third of the preview for a seat nobody holds yet.
        """
        preview = [1 - x if mirrored else x for x, _ in centers]
        open_seats = 3 - len(self.centers)
        newcomers = [i for i, (x, _) in enumerate(centers)
                     if not any(math.dist(centers[i], self.centers[role]) <= self.NEAR for role in self.centers)]
        if len(centers) == 3 and len(newcomers) == open_seats:
            order = sorted(range(3), key=lambda i: preview[i])
            seats = [0] * 3
            for rank, i in enumerate(order):
                seats[i] = self.ROLE_OF_THIRD[rank]
            return seats
        spot = {role: (1 - self.home[role][0] if mirrored else self.home[role][0]) if role in self.home
                else (self.ROLE_OF_THIRD.index(role) + .5) / 3 for role in (1, 2, 3)}
        return [min(spot, key=lambda role: abs(x - spot[role])) for x in preview]

    def update(self, observations, arms, mirrored, now):
        """Roles for this frame's bodies. arms: one ArmSigns per observation, in the same order."""
        centers = [o[0] for o in observations]
        seats = self.seats_for(centers, mirrored)
        claimed = sorted(self.centers)
        assigned = {}
        if claimed:
            costs = [[math.dist(self.home[role], c)
                      if seats[i] == role and (math.dist(self.home[role], c) <= self.NEAR
                                               or math.dist(self.centers[role], c) <= self.NEAR) else math.inf
                      for i, c in enumerate(centers)] for role in claimed]
            tracker = PerformerTracker(len(claimed))
            tracker.positions = [self.centers[role] for role in claimed]
            assigned = {claimed[slot - 1]: index for slot, index in tracker.assign(centers, costs).items()}
        free = [i for i in range(len(centers)) if i not in assigned.values()]
        for role in claimed:
            if role in assigned:
                self.missing_since.pop(role, None)
                continue
            since = self.missing_since.setdefault(role, now)
            own = [i for i in free if seats[i] == role]
            if own and now - since >= self.RETURN:
                index = min(own, key=lambda i: abs(centers[i][0] - self.home[role][0]))
                assigned[role] = index
                free.remove(index)
                self.missing_since.pop(role, None)
        for role, index in assigned.items():
            self.centers[role] = centers[index]

        # Claiming an empty seat by holding both arms up.
        self.progress = [1. if role in self.centers else 0. for role in (1, 2, 3)]
        for role in (1, 2, 3):
            if role in self.centers:
                self.holds.pop(role, None)
                continue
            holding = [i for i in free if seats[i] == role and arms[i].arms == 3]
            hold = self.holds.get(role)
            if holding:
                if hold is None or now - hold[1] > self.GRACE:
                    hold = self.holds[role] = [now, now]
                hold[1] = now
                if now - hold[0] >= self.HOLD:
                    index = min(holding, key=lambda i: abs((1 - centers[i][0] if mirrored else centers[i][0])
                                                          - (self.ROLE_OF_THIRD.index(role) + .5) / 3))
                    self._claim(role, centers[index], now)
                    assigned[role] = index
                    free.remove(index)
                    continue
            elif hold is not None and now - hold[1] > self.GRACE:
                del self.holds[role]
                hold = None
            if hold is not None:
                self.progress[role - 1] = min(.99, (hold[1] - hold[0]) / self.HOLD)

        # Or all three seats steadily filled, one body each.
        counts = [seats.count(role) for role in (1, 2, 3)]
        if not self.centers and counts == [1, 1, 1]:
            if self.full_since is None:
                self.full_since = now
            elif now - self.full_since >= self.AUTO:
                for i, role in enumerate(seats):
                    self._claim(role, centers[i], now)
                    assigned[role] = i
        else:
            self.full_since = None
        return assigned

    def _claim(self, role, center, now):
        self.centers[role] = self.home[role] = center
        self.missing_since.pop(role, None)
        self.holds.pop(role, None)
        self.progress[role - 1] = 1.


class SteadySigns:
    """Report a sign once it shows in 2 of the last 4 hand frames.

    One misread frame then neither drops a sign that is being held nor fakes one that is not there.
    """
    def __init__(self, frames=4, needed=2, memory=.3):
        self.frames, self.needed, self.memory = frames, needed, memory
        self.history = {}

    def _recent(self, key, value, now):
        seen = self.history.setdefault(key, deque(maxlen=self.frames))
        while seen and now - seen[0][0] > self.memory:
            seen.popleft()
        seen.append((now, value))
        return [past for _, past in seen]

    def bits(self, key, mask, now):
        """Each bit of a mask is its own sign."""
        values = self._recent(key, mask, now)
        steady, bit = 0, 1
        while bit <= max(values):
            if sum(1 for value in values if value & bit) >= self.needed:
                steady |= bit
            bit <<= 1
        return steady

    def choice(self, key, value, now):
        """One of several exclusive signs, such as a shelf number; 0 is none."""
        values = self._recent(key, value, now)
        counts = Counter(value for value in values if value)
        if not counts or max(counts.values()) < self.needed:
            return 0
        most = max(counts.values())
        return next(value for value in reversed(values) if counts.get(value) == most)


class PerformerTracker:
    """Small-group nearest-position assignment with ambiguity rejection.

    This is not biometric identity. Crossings/long occlusions may need manual reset.
    """
    def __init__(self, count, max_distance=.20):
        if not 1 <= count <= MAX_PLAYERS:
            raise ValueError("Choose 1, 2, or 3 people")
        self.count = count
        self.max_distance = max_distance
        self.positions = None

    def reset(self):
        self.positions = None

    def assign(self, centers, costs=None):
        if self.positions is None:
            if len(centers) < self.count:
                return {}
            order = sorted(range(len(centers)), key=lambda i: centers[i][0])[:self.count]
            self.positions = [centers[i] for i in order]
            return {slot + 1: index for slot, index in enumerate(order)}
        candidates = []
        for assignment in itertools.product(range(-1, len(centers)), repeat=self.count):
            used = [i for i in assignment if i >= 0]
            if len(set(used)) != len(used):
                continue
            distances = [(math.dist(self.positions[s], centers[i]) if costs is None else costs[s][i])
                         for s, i in enumerate(assignment) if i >= 0]
            limit = self.max_distance if costs is None else math.inf
            if any(not math.isfinite(d) or d > limit for d in distances):
                continue
            candidates.append((-len(used), sum(distances), assignment))
        candidates.sort()
        best = candidates[0]
        # Avoid arbitrary role swaps when two assignments are almost equally plausible: as in Diva, only the
        # players whose role differs between the near-tied options pause; everyone else keeps playing.
        plausible = [plan for count, cost, plan in candidates
                     if count == best[0] and cost - best[1] < .015]
        result = {s + 1: i for s, i in enumerate(best[2])
                  if i >= 0 and all(plan[s] == i for plan in plausible)}
        for slot, index in result.items():
            self.positions[slot - 1] = centers[index]
        return result


def requested_count(data):
    """Validate Unity's local count request without changing tracking on bad input."""
    try:
        value = json.loads(data)
        if isinstance(value, dict) and value.get('version') == 1:
            count = value.get('performerCount')
            if type(count) is int and 1 <= count <= MAX_PLAYERS:
                return count
    except (ValueError, UnicodeError):
        pass
    return None


PREVIEW_PIECE = 8000   # bytes of JPEG per datagram, under macOS's usual 9216-byte UDP send limit


def encode_sharp_preview(frame, cv2, longest=960, limit=180_000):
    """A preview sharp enough to check hands and faces; split_preview() sends it in pieces."""
    height, width = frame.shape[:2]
    scale = min(1., longest / max(width, height))
    preview = cv2.resize(frame, (max(1, round(width * scale)), max(1, round(height * scale))),
                         interpolation=cv2.INTER_AREA) if scale < 1 else frame
    for quality in (82, 70, 55, 40):
        ok, encoded = cv2.imencode('.jpg', preview, [cv2.IMWRITE_JPEG_QUALITY, quality])
        if ok and len(encoded) <= limit:
            return encoded.tobytes()
    return None


def split_preview(jpeg, number):
    """Datagrams of b'DPV1', frame number, piece index, piece count, then that piece of the JPEG."""
    pieces = [jpeg[start:start + PREVIEW_PIECE] for start in range(0, len(jpeg), PREVIEW_PIECE)]
    return [b'DPV1' + bytes((number & 255, index, len(pieces))) + piece for index, piece in enumerate(pieces)]


def encode_preview(frame, cv2):
    """Fit one low-latency JPEG into a local UDP datagram, preserving aspect ratio."""
    height, width = frame.shape[:2]
    scale = min(320 / width, 240 / height)
    preview = cv2.resize(frame, (max(1, round(width * scale)), max(1, round(height * scale))))
    # Stay below macOS's commonly configured 9216-byte UDP send limit.
    # JPEG size depends on scene detail, so reduce quality and then dimensions.
    for _ in range(4):
        for quality in (65, 45, 25):
            ok, encoded = cv2.imencode('.jpg', preview, [cv2.IMWRITE_JPEG_QUALITY, quality])
            if ok and len(encoded) <= 8000:
                return encoded.tobytes()
        h, w = preview.shape[:2]
        preview = cv2.resize(preview, (max(1, w // 2), max(1, h // 2)))
    return None



def hand_measurements(landmarks):
    """Return four finger bend cosines and normalized thumb spread, or None."""
    def xyz(index):
        point = landmarks[index]
        return (point.x, point.y, point.z)

    def bend_cosine(mcp, pip, tip):
        a = tuple(x - y for x, y in zip(xyz(mcp), xyz(pip)))
        b = tuple(x - y for x, y in zip(xyz(tip), xyz(pip)))
        denominator = math.hypot(*a) * math.hypot(*b)
        return sum(x*y for x,y in zip(a,b)) / denominator if denominator > 1e-8 else 1.

    angles = tuple(bend_cosine(i, i + 1, i + 3) for i in (5, 9, 13, 17))
    palm = math.dist(xyz(0), xyz(9))
    if palm < 1e-6:
        return None
    return angles, math.dist(xyz(4), xyz(5)) / palm


FINGER_STRAIGHT = -.66
OPEN_PALM_FINGER = -.25
THUMB_SPREAD = .66
# Counting fingers: straighter than the first is up, more bent than the second is down,
# and only the narrow band between them is too unclear to call.
COUNT_STRAIGHT = -.55
COUNT_BENT = -.35


def shop_number(landmarks):
    """Read a held finger count in hand-local 3D coordinates."""
    if len(landmarks) != 21:
        return 0
    measures = hand_measurements(landmarks)
    if measures is None:
        return 0
    angles, spread = measures
    if any(not math.isfinite(a) or COUNT_STRAIGHT <= a < COUNT_BENT for a in angles):
        return 0
    fingers = tuple(a < COUNT_STRAIGHT for a in angles)
    # Distinguish an open thumb from one folded across the palm, on either hand.
    def delta(a, b):
        return tuple(getattr(landmarks[a], k) - getattr(landmarks[b], k) for k in ('x', 'y', 'z'))
    across = delta(5, 17)
    projection = sum(x*y for x, y in zip(across, delta(4, 5)))
    thumb = spread > THUMB_SPREAD and projection > .15 * sum(x*x for x in across)
    if fingers == (True, False, False, False):
        return 1
    if fingers == (True, True, False, False):
        return 3 if thumb else 2
    if fingers in ((True, True, True, False), (False, True, True, True)):
        return 3
    return 4 if all(fingers) and not thumb else 0


def hand_shape(landmarks):
    """Return the special sign and whether the palm is open."""
    measurements = hand_measurements(landmarks)
    if measurements is None:
        return 0, False
    angles, spread = measurements
    fingers = tuple(angle < FINGER_STRAIGHT for angle in angles)
    # An open palm tolerates one curled or obscured finger.
    open_fingers = sum(angle < OPEN_PALM_FINGER for angle in angles)
    thumb_out = spread > THUMB_SPREAD
    if open_fingers >= 3:
        return 6, True
    if not any(fingers) and (not thumb_out or all(angle > .1 for angle in angles)):
        return 5, False
    return 0, False


BOSS_FIST, BOSS_PALM, BOSS_VEE = 1, 2, 4


def boss_pose_mask(matched):
    """Battle signs for one rider: fist, open palm and V (index + middle up), as bits."""
    mask = 0
    for _, _, world in matched:
        shape, open_palm = hand_shape(world)
        if shape == 5:
            mask |= BOSS_FIST
        elif open_palm:
            mask |= BOSS_PALM
        # V: index and middle straight, ring and little curled. The thumb may rest anywhere,
        # unlike the shop's 2, where a thumb held out makes it a 3.
        measures = hand_measurements(world)
        if measures and all(a < COUNT_STRAIGHT for a in measures[0][:2]) and all(a >= COUNT_BENT for a in measures[0][2:]):
            mask |= BOSS_VEE
    return mask


def guide_gesture(image, world, aspect):
    """Menu-only signs, independent of rider assignments and handedness."""
    if len(image) != 21 or len(world) != 21:
        return 0
    shape = hand_measurements(world)
    if shape is None:
        return 0
    def point(i):
        return (world[i].x, world[i].y, world[i].z)
    palm = math.dist(point(0), point(9))
    angles, _ = shape
    # OK: the index and thumb form a ring, with the other fingers visible.
    # A loose ring counts: the tips may sit a little apart and the open fingers need not be ramrod straight.
    if (math.dist(point(4), point(8)) < .42 * palm and angles[0] > -.68
            and sum(a < -.35 for a in angles[1:]) >= 2):
        return 1
    # A raised thumb must project upward in the camera, even on a mirrored feed.
    rise = image[2].y - image[4].y
    sideways = abs(image[2].x - image[4].x) * aspect
    span = math.hypot((image[9].x-image[0].x)*aspect, image[9].y-image[0].y)
    if (all(a > -.45 for a in angles) and rise > max(.30 * span, .85 * sideways)
            and image[4].y < image[3].y
            and math.dist(point(4), point(2)) > .53 * palm
            and math.dist(point(4), point(8)) > .40 * palm):
        return 2
    return 0


def palm_direction(image_hand, aspect, mirrored=False):
    """Read the palm's in-plane orientation from a single camera frame."""
    wrist = image_hand[0]
    tips = [image_hand[i] for i in (8, 12, 16, 20)]
    dx = sum(point.x - wrist.x for point in tips) * aspect / len(tips)
    dy = sum(point.y - wrist.y for point in tips) / len(tips)
    if mirrored:
        dx = -dx
    if math.hypot(dx, dy) < .007:
        return 0
    if abs(dx) > 1.10 * abs(dy):
        return 3 if dx < 0 else 4
    if abs(dy) > 1.10 * abs(dx):
        return 1 if dy < 0 else 2
    return 0


def finger_fan(world):
    """Tip span / knuckle span, in hand-local 3D. Leave a dead band between poses."""
    def position(i):
        p = world[i]
        return p.x, p.y, p.z
    measurements = hand_measurements(world)
    if not measurements or any(a >= OPEN_PALM_FINGER for a in measurements[0]):
        return None
    width = math.dist(position(5), position(17))
    if width < 1e-6:
        return None
    ratio = math.dist(position(8), position(20)) / width
    if ratio <= 1.28:
        return "together"
    return "spread" if ratio >= 1.38 else None


def rhythm_hand_mask(image_hand, world_hand, aspect, mirrored=False):
    action, open_palm = hand_shape(world_hand)
    if not open_palm:
        return 16 if action == 5 else 0
    fan = finger_fan(world_hand)
    if fan == "spread":
        return 32
    direction = palm_direction(image_hand, aspect, mirrored) if fan == "together" else 0
    return 1 << (direction - 1) if direction in (1, 3, 4) else 0


def seat_owner(hand, observations, aspect):
    """Whose space a hand is in, for when the body model does not see that wrist.

    Players sit side by side, so a hand held in front of one player's chest or face is theirs.
    """
    wrist = hand[0]
    seats = []
    for index, (_, _, _, pose) in enumerate(observations):
        left, right = pose[11], pose[12]
        if min(left.visibility, left.presence, right.visibility, right.presence) < .42:
            continue
        centre = (left.x + right.x) / 2
        width = max(abs(left.x - right.x), .02)
        across = abs(wrist.x - centre) / width
        below = (wrist.y - (left.y + right.y) / 2) / aspect / width    # in shoulder widths
        if across <= .9 and -2. <= below <= 2.2:
            seats.append((across, index, 15 if wrist.x >= centre else 16))
    seats.sort()
    if not seats or (len(seats) > 1 and seats[1][0] - seats[0][0] < .25):
        return None
    return seats[0][1], seats[0][2]


def wrist_owner(hand, observations, aspect):
    wrist = hand[0]
    nearest = []
    for index, (_, _, _, pose) in enumerate(observations):
        distances = [(math.hypot((pose[j].x - wrist.x) * aspect, pose[j].y - wrist.y), j)
                     for j in (15, 16) if min(pose[j].visibility, pose[j].presence) >= .42]
        if distances:
            distance, joint = min(distances)
            nearest.append((distance, index, joint))
    nearest.sort()
    if not nearest or nearest[0][0] > .22:
        # No body wrist near this hand (hidden, or misjudged by the body model): go by seat.
        return seat_owner(hand, observations, aspect)
    distance, index, joint = nearest[0]
    if len(nearest) > 1:
        next_distance = nearest[1][0]
        # A clearly closer wrist can own the hand even when players stand close.
        if next_distance - distance < .018 and distance > .65 * next_distance:
            return None
    return index, joint


def rider_hands(result, observations, assignments, solo, aspect, role=1):
    index = assignments.get(role)
    hands = []
    for image_hand, world_hand in zip(result.hand_landmarks, result.hand_world_landmarks):
        wrist = image_hand[0]
        if not solo:
            owner = wrist_owner(image_hand, observations, aspect)
            if owner is None or owner[0] != index:
                continue
        size = math.hypot((image_hand[9].x - wrist.x) * aspect, image_hand[9].y - wrist.y)
        if size > .005:
            hands.append((size, image_hand, world_hand))
    return hands


ARM_UP = .45       # a wrist this many shoulder widths above the shoulder line counts as a raised arm (about chin height)
LEAN = .28         # head this many shoulder widths off the middle of the shoulders, helped by a tilted shoulder line


class ArmSigns:
    """One player's large movements. Left and right are the player's own left and right.

    visible     the body model sees at least one wrist
    left, right that arm is raised
    lean        +1 leaning to the player's own left, -1 to their right, 0 upright
    amount      how far they lean, 0 to 1, for steering by degrees
    """
    __slots__ = ('visible', 'left', 'right', 'lean', 'amount')

    def __init__(self, visible=False, left=False, right=False, lean=0, amount=None):
        self.visible, self.left, self.right, self.lean = visible, left, right, lean
        self.amount = (1. if lean else 0.) if amount is None else amount

    @property
    def arms(self):
        """0 none, 1 left arm, 2 right arm, 3 both arms: also the shelf number for the first three shelves."""
        return (1 if self.left else 0) | (2 if self.right else 0)

    @property
    def shelf(self):
        """1 left arm, 2 right arm, 3 both arms, 4 arms down and leaning right."""
        return self.arms or (4 if self.lean < 0 else 0)

    @property
    def rhythm(self):
        """Beat-lane bits: left arm is the Left cue, right arm the Right cue, both arms the Up cue."""
        return (0, 4, 8, 1)[self.arms]

    @property
    def battle(self):
        """Battle sign bits: left arm, right arm, both arms."""
        return (0, 1, 2, 4)[self.arms]


def arm_signs(pose, aspect):
    """Read raised arms and a sideways lean from the body model alone.

    These are large movements, so they work at a distance where fingers cannot be told apart.
    """
    signs = ArmSigns()
    centre, width, quality = shoulder_line(pose, 1 / aspect)
    if quality < .42:
        return signs
    shoulder_y = (pose[11].y + pose[12].y) / 2
    for wrist in (15, 16):                                # 15 is the player's own left wrist, 16 the right
        joint = pose[wrist]
        if min(joint.visibility or 0, joint.presence or 0) < .5:
            continue
        signs.visible = True
        if (shoulder_y - joint.y) / aspect / width >= ARM_UP:
            if wrist == 15:
                signs.left = True
            else:
                signs.right = True
    nose = pose[0]
    if min(nose.visibility or 0, nose.presence or 0) >= .5:
        # A player's left is on the right of the camera image. Leaning left moves the head that way and
        # drops the left shoulder; the head counts for more, since a raised arm also tips the shoulders.
        head = (nose.x - centre) / width
        tilt = (pose[11].y - pose[12].y) / aspect / width
        lean = head + .5 * tilt
        signs.lean = 1 if lean >= LEAN else -1 if lean <= -LEAN else 0
        # Half strength at the threshold, full strength at about twice that lean.
        signs.amount = min(1., .5 + .5 * (abs(lean) - LEAN) / LEAN) if signs.lean else 0.
    return signs


def stage_signs(stages, hands, arms, observations, assignments, aspect, mirrored, solo, steady, now, active_wrists=None):
    """Everything the game reads from the players this frame, for the stages Unity has switched on.

    stages is (guide, giraffes, boss, shop, rhythm). The signs are arm movements and leans (see ArmSigns).
    hands is the hand model's result, or None when it is not running; an OK sign is then simply not looked for.
    """
    guide, neck_game, boss_hands, shopping, recognize_hands = stages
    fields = {'rhythmMask': 0, 'rhythmHandVisible': False}

    def bits(roles, test):
        return sum(1 << (role - 1) for role in roles if role in arms and test(arms[role]))

    seen = bits((1, 2, 3), lambda player: player.visible)
    if guide:
        confirmed = bits((1, 2, 3), lambda player: player.arms != 0)
        if hands is not None:
            for role in (1, 2, 3):
                if any(guide_gesture(image, world, aspect) == 1
                       for _, image, world in rider_hands(hands, observations, assignments, False, aspect, role)):
                    confirmed |= 1 << (role - 1)
        fields['okRoles'] = steady.bits('ok', confirmed, now)
        fields['gestureHandsVisible'] = seen
    if neck_game:
        # Giraffes lean towards the diamond. x is in camera coordinates, like a palm direction.
        palms = [dict(slot=role, x=arms[role].lean * arms[role].amount, y=0.) for role in (2, 3)
                 if role in arms and arms[role].lean]
        if mirrored:
            for palm in palms:
                palm['x'] = -palm['x']
        fields['giraffePalms'] = palms
        fields['gestureHandsVisible'] = fields.get('gestureHandsVisible', 0) | bits((2, 3), lambda player: True)
    if boss_hands:
        fields['bossVisible'] = bits((1, 2, 3), lambda player: True)
        fields['bossFists'] = steady.bits('fists', bits((1, 2, 3), lambda player: player.arms != 0), now)
        fields['bossPoses'] = steady.bits('poses', sum(
            arms[role].battle << (3 * (role - 1)) for role in (1, 2, 3) if role in arms), now)
    if shopping:
        fields['shelfDigits'] = [steady.choice(('shelf', role), arms[role].shelf if role in arms else 0, now)
                                 for role in (1, 2, 3)]
        fields['gestureHandsVisible'] = bits((1, 2, 3), lambda player: True)
    if recognize_hands and (solo or 1 in assignments):
        driver = arms.get(1)
        fields['rhythmHandVisible'] = driver is not None
        fields['rhythmMask'] = steady.bits('rhythm', driver.rhythm if driver else 0, now)
    return fields


def shirt_colour(frame, pose, cv2):
    """Coarse colour of the upper shirt, used only in memory for role continuity."""
    left, right = pose[11], pose[12]
    s = abs(left.x - right.x)
    x, y = (left.x + right.x) / 2, (left.y + right.y) / 2
    if s < .035 or not (0 < x < 1 and 0 < y < 1):
        return None
    height, width = frame.shape[:2]
    # Sample below the shoulder line, towards the centre of the shirt.
    chest_y = min(s * width / height, .22)
    top, bottom = y + .22 * chest_y, y + .48 * chest_y
    start, end = x - .21 * s, x + .21 * s
    for joint in (13, 14, 15, 16, 19, 20):
        limb = pose[joint]
        if min(limb.visibility, limb.presence) >= .5 and (
                start - .12 * s < limb.x < end + .12 * s and
                top - .12 * chest_y < limb.y < bottom + .12 * chest_y):
            return None
    crop = frame[int(height * top):int(height * min(1, bottom)),
                 int(width * max(0, start)):int(width * min(1, end))]
    if not crop.size:
        return None
    small = cv2.resize(crop, (16, 16), interpolation=cv2.INTER_AREA)
    lab = cv2.cvtColor(small, cv2.COLOR_BGR2LAB)
    return cv2.mean(lab)[:3]


class HandWave:
    """Recognise a complete side-to-side wave relative to the shoulders."""
    def __init__(self):
        self.samples = (deque(), deque())
        self.colours = deque(maxlen=12)
        self.wrist_visible = False

    def observe(self, pose, now):
        width = abs(pose[11].x - pose[12].x)
        threshold = max(.020, min(.058, .36 * width))
        center_x = (pose[11].x + pose[12].x) / 2
        strokes = 0
        self.wrist_visible = False
        for wrist, samples in zip((15, 16), self.samples):
            point = pose[wrist]
            if not (min(point.visibility, point.presence) >= .48 and 0 < point.x < 1 and 0 < point.y < 1):
                continue
            self.wrist_visible = True
            if samples and now - samples[-1][0] > .50:
                samples.clear()
            samples.append((now, point.x - center_x, point.y))
            while now - samples[0][0] > 2.20:
                samples.popleft()
            _, extreme, start_y = samples[0]
            direction = count = 0
            for _, x, y in samples:
                if abs(y - start_y) > .12:
                    extreme, start_y, direction, count = x, y, 0, 0
                elif abs(x - extreme) >= threshold and (direction == 0 or (x - extreme) * direction < 0):
                    direction = 1 if x > extreme else -1
                    extreme = x
                    count += 1
                elif direction and (x - extreme) * direction > 0:
                    extreme = x
            strokes = max(strokes, count)
        return strokes


class RideRoles:
    """Bind with a wave and reserve each role through tracking interruptions."""
    def __init__(self):
        self.centers = {}
        self.seats_fixed = False
        self.full_frames = 0
        self.colours = {}
        self.last_seen = {}
        self.request_done = 0
        self.wave_request = 0
        self.wave_tracks = []
        self.pending_wave = None
        self.wave_progress = 0
        self.wave_wrist_visible = False
        self.wave_conflict = False

    def auto_trio(self, observations, mirrored):
        """Bind riders by seat: left giraffe (P3), elephant (P1), right giraffe (P2) across the preview.

        Until all three have sat in view for a moment the seating may still be corrected.
        After that the seats are fixed for the session: a role only ever goes to whoever is in its seat.
        """
        frames = [o[0] for o in observations]
        roles = list(self.centers)
        assigned = {}
        if roles:
            tracker = PerformerTracker(len(roles), max_distance=.16)
            tracker.positions = [self.centers[r] for r in roles]
            assigned = {roles[s-1]: i for s, i in tracker.assign(frames).items()}
        preview_x = [1-x if mirrored else x for x, _ in frames]
        ordered = sorted(range(len(frames)), key=lambda i: preview_x[i])
        if len(frames) == 3 and len(assigned) < 3 and not self.seats_fixed:
            # Three bodies in view settle it, however close they sit.
            assigned = dict(zip((3, 1, 2), ordered))
        else:
            # Seat each unmatched body on the correct side of the riders already seated, at the nearest
            # free seat: the remembered seats once they are fixed, the usual thirds of the picture before.
            anchors = ({role: (1 - x if mirrored else x) for role, (x, _) in self.centers.items()}
                       if self.seats_fixed else {1: .5, 2: .83, 3: .17})
            seat = {3: 0, 1: 1, 2: 2}
            for i in ordered:
                if i in assigned.values():
                    continue
                free = [role for role in anchors if role not in assigned and all(
                    (preview_x[j] < preview_x[i]) == (seat[other] < seat[role]) for other, j in assigned.items())]
                if free:
                    assigned[min(free, key=lambda role: abs(preview_x[i] - anchors[role]))] = i
        self.centers.update({r: frames[i] for r, i in assigned.items()})
        self.full_frames = self.full_frames + 1 if len(assigned) == 3 else 0
        if self.full_frames >= 10:
            self.seats_fixed = True
        return assigned

    def _match_bound(self, centers, colours, now):
        roles = list(self.centers)
        if not roles:
            return {}
        costs = []
        for role in roles:
            colour = self.colours[role]
            fresh = now - self.last_seen[role] <= 2.
            distinct = colour is not None and all(
                other is not None and math.dist(other, colour) > 42
                for key, other in self.colours.items() if key != role)
            row = []
            for center, sample in zip(centers, colours):
                distance = math.dist(center, self.centers[role])
                difference = math.dist(colour, sample) if colour is not None and sample is not None else None
                continuous = fresh and distance <= .10 and (difference is None or difference <= 40)
                returning = distinct and distance <= .16 and difference is not None and difference <= 26
                row.append(distance + .002 * (difference or 0) if continuous or returning else math.inf)
            costs.append(row)
        tracker = PerformerTracker(len(roles))
        tracker.positions = [self.centers[role] for role in roles]
        return {roles[slot - 1]: index for slot, index in tracker.assign(centers, costs).items()}

    def enroll(self, observations, role, request, now, colours=None):
        centers = [o[0] for o in observations]
        if colours is None:
            colours = [None] * len(centers)
        assigned = self._match_bound(centers, colours, now)
        for key, index in assigned.items():
            old_colour, sample = self.colours[key], colours[index]
            if sample is not None and old_colour is not None and math.dist(old_colour, sample) <= 24:
                # Follow gradual lighting changes without replacing the reference with an occluding arm.
                self.colours[key] = tuple(.94 * old + .06 * new for old, new in zip(old_colour, sample))
            elif sample is not None and old_colour is None:
                self.colours[key] = sample
            self.centers[key] = centers[index]
            self.last_seen[key] = now

        self.wave_progress = 0
        self.wave_wrist_visible = self.wave_conflict = False
        if role not in (1, 2, 3) or request == self.request_done:
            self.pending_wave = None
            self.wave_tracks.clear()
            return assigned
        if request != self.wave_request:
            self.pending_wave = None
            self.wave_tracks.clear()
            self.wave_request = request
        occupied = {index for key, index in assigned.items() if key != role}
        reserved = [center for key, center in self.centers.items() if key != role and key not in assigned]
        tracks = []
        waving = []
        for index, (center, _, _, pose) in enumerate(observations):
            # A missing bound rider's space cannot be used to enrol a different role.
            if (index in occupied or observations[index][2][4] < .5
                    or any(math.dist(center, old) < .10 for old in reserved)):
                continue
            nearby = [wave for old, wave in self.wave_tracks if math.dist(center, old) < .065]
            wave = nearby[0] if len(nearby) == 1 else HandWave()
            if any(tracked is wave for _, tracked in tracks):
                wave = HandWave()
            tracks.append((center, wave))
            if colours[index] is not None:
                wave.colours.append(colours[index])
            strokes = wave.observe(pose, now)
            self.wave_wrist_visible |= wave.wrist_visible
            self.wave_progress = max(self.wave_progress, min(strokes, 2))
            if wave.wrist_visible and strokes >= 2:
                waving.append((index, strokes, wave))
        self.wave_tracks = tracks
        self.wave_conflict = len(waving) > 1
        if len(waving) != 1:
            self.pending_wave = None
        else:
            index, _, wave = waving[0]
            if self.pending_wave is None or self.pending_wave[0] is not wave:
                self.pending_wave = (wave, now)
                return assigned
            if now - self.pending_wave[1] < .10:
                return assigned
            assigned[role] = index
            self.centers[role] = centers[index]
            samples = wave.colours
            self.colours[role] = tuple(median(channel) for channel in zip(*samples)) if samples else None
            self.last_seen[role] = now
            self.request_done = request
            self.pending_wave = None
            self.wave_tracks.clear()
        return assigned


def giraffe_palms(result, observations, assignments, aspect, active_wrists=None, now=0):
    candidates = {}
    for hand, world in zip(result.hand_landmarks, result.hand_world_landmarks):
        # Giraffes have no Open sign to confuse it with, so any open hand that points sideways steers.
        if not hand_shape(world)[1] or palm_direction(hand, aspect) not in (3, 4):
            continue
        owner = wrist_owner(hand, observations, aspect)
        if owner is None:
            continue
        index, joint = owner
        role = next((r for r, i in assignments.items() if i == index), None)
        if role not in (2, 3):
            continue
        dx = sum(hand[i].x-hand[0].x for i in (8, 12, 16, 20)) * aspect / 4
        dy = sum(hand[0].y-hand[i].y for i in (8, 12, 16, 20)) / 4
        size = math.hypot(dx, dy)
        if size > .009:
            candidates.setdefault(role, []).append((size, joint, dx/size, dy/size))
    palms = []
    for role, hands in candidates.items():
        if active_wrists is not None and role in active_wrists:
            previous, seen = active_wrists[role]
            if now - seen < .32:
                hands = [h for h in hands if h[1] == previous]
                if not hands:
                    continue
        _, wrist, x, y = max(hands)
        if active_wrists is not None:
            active_wrists[role] = wrist, now
        palms.append(dict(slot=role, x=x, y=y))
    return palms


def main():
    from computer_webcam import open_webcam
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--people', type=int, choices=range(1, MAX_PLAYERS + 1), default=3)
    parser.add_argument('--no-window', action='store_true', help='Preview is displayed inside Unity instead')
    parser.add_argument('--upper-body-only', action='store_true', help='Use shoulders and hands; feet and hips may be out of frame')
    parser.add_argument('--camera', type=int, default=0)
    parser.add_argument('--port', type=int, default=5055)
    parser.add_argument('--model', type=Path, default=Path(__file__).parent / 'pose_landmarker_full.task')
    parser.add_argument('--download-model', action='store_true', help='Download the official model if missing')
    parser.add_argument("--check-models", action="store_true", help="Verify the desktop package without opening a webcam")
    parser.add_argument("--watch-stdin", action="store_true", help="Exit when the launching game closes its pipe")
    args = parser.parse_args()
    if args.watch_stdin:
        import os
        import sys
        import threading
        def wait_for_game():
            sys.stdin.readline()
            os._exit(0)
        threading.Thread(target=wait_for_game, daemon=True).start()
    if not 1024 <= args.port <= 65533:
        parser.error('--port must be between 1024 and 65533')
    if not args.model.exists():
        if not args.download_model:
            parser.error('Model missing. Run again with --download-model (internet required).')
        import urllib.request
        args.model.parent.mkdir(parents=True, exist_ok=True)
        temporary = args.model.with_suffix('.download')
        print('Downloading the official MediaPipe pose model...')
        urllib.request.urlretrieve(MODEL_URL, temporary)
        temporary.replace(args.model)
    import cv2
    import mediapipe as mp
    import numpy as np
    from mediapipe.tasks import python
    from mediapipe.tasks.python import vision

    options = vision.PoseLandmarkerOptions(
        base_options=python.BaseOptions(model_asset_path=str(args.model)),
        running_mode=vision.RunningMode.VIDEO, num_poses=MAX_PLAYERS,
        min_pose_detection_confidence=.5, min_pose_presence_confidence=.5,
        min_tracking_confidence=.5)
    hand_model = Path(__file__).with_name('hand_landmarker.task')
    guide_options = vision.GestureRecognizerOptions(
        base_options=python.BaseOptions(model_asset_path=str(Path(__file__).with_name('gesture_recognizer.task'))),
        running_mode=vision.RunningMode.VIDEO, num_hands=2 * MAX_PLAYERS,
        min_hand_detection_confidence=.42, min_hand_presence_confidence=.42)
    if args.check_models:
        with vision.GestureRecognizer.create_from_options(guide_options):
            pass
        with vision.PoseLandmarker.create_from_options(options):
            with vision.HandLandmarker.create_from_options(vision.HandLandmarkerOptions(
                    base_options=python.BaseOptions(model_asset_path=str(hand_model)))):
                print("Desktop pose and hand models ready.")
        return
    recognize_hands = False
    opening_registration = False
    automatic_trio = False
    guide = False
    shopping = False
    mirrored = True
    boss_hands = False
    neck_game = False
    active_wrists = {}
    steady = SteadySigns()
    roles = RideRoles()
    seats = SeatClaims()
    role_session = bind_role = bind_request = solo_role = 0
    tracker = PerformerTracker(args.people)
    camera = open_webcam(args.camera)
    sender = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    try:
        sender.bind(('127.0.0.1', args.port + 1))
        sender.setblocking(False)
    except OSError:
        camera.release()
        sender.close()
        raise SystemExit('Another camera bridge is already running. Close its preview with Q first.')
    edges = [(11, 12), (11, 23), (12, 24), (23, 24), (11, 13), (13, 15),
             (12, 14), (14, 16), (23, 25), (25, 27), (24, 26), (26, 28),
             (27, 29), (29, 31), (27, 31), (28, 30), (30, 32), (28, 32),
             (0, 7), (0, 8), (7, 11), (8, 12)]
    colors = [(100, 230, 100), (255, 180, 80), (100, 160, 255)]
    previous_timestamp = -1
    last_preview = 0.0
    preview_number = 0
    print('Stand side by side, all visible. During role setup, wave one hand side to side.')
    print('R: reset identities (then recalibrate in Unity). Q: quit.')
    try:
        # Load models off the capture loop so the preview starts with the first frame.
        # A single loader starts the hand model first and closes both before camera teardown.
        with ExitStack() as detectors, ThreadPoolExecutor(max_workers=1) as loader:
            def load(factory, config):
                return detectors.enter_context(factory(config))

            hand_future = None
            if READ_HANDS and hand_model.is_file():
                hand_options = vision.HandLandmarkerOptions(
                    base_options=python.BaseOptions(model_asset_path=str(hand_model)),
                    running_mode=vision.RunningMode.VIDEO, num_hands=2 * MAX_PLAYERS,
                    # Low bars find small, far hands; a hand only counts once it is matched to a player.
                    min_hand_detection_confidence=.30, min_hand_presence_confidence=.30,
                    min_tracking_confidence=.35)
                hand_future = loader.submit(load, vision.HandLandmarker.create_from_options, hand_options)
            def load_people_finder():
                def picture(crop):
                    return mp.Image(image_format=mp.ImageFormat.SRGB, data=np.ascontiguousarray(crop))
                def settings(mode, count):
                    return vision.PoseLandmarkerOptions(
                        base_options=python.BaseOptions(model_asset_path=str(args.model)),
                        running_mode=mode, num_poses=count,
                        min_pose_detection_confidence=.5, min_pose_presence_confidence=.5,
                        min_tracking_confidence=.5)
                # One follower per player, each fed only that player's slice of the frame.
                followers = [load(vision.PoseLandmarker.create_from_options, settings(vision.RunningMode.VIDEO, 1))
                             for _ in range(MAX_PLAYERS)]
                scanner = load(vision.PoseLandmarker.create_from_options, settings(vision.RunningMode.IMAGE, 2))
                return PeopleFinder(
                    [lambda crop, at, d=d: d.detect_for_video(picture(crop), at).pose_landmarks for d in followers],
                    lambda crop: scanner.detect(picture(crop)).pose_landmarks)
            pose_future = loader.submit(load_people_finder)
            poses = []
            observations, assignments = [], {}
            next_pose_time = 0
            while True:
                for _ in range(32):
                    try:
                        data, address = sender.recvfrom(1024)
                    except BlockingIOError:
                        break
                    if address == ('127.0.0.1', args.port):
                        try:
                            command = json.loads(data)
                            if isinstance(command, dict) and command.get('version') == 1:
                                mirrored = command.get('mirrorPreview', mirrored) is True
                                automatic_trio = command.get('autoTrio') is True
                                guide = command.get('guideHands') is True
                                shopping = command.get('shopHands') is True
                                recognize_hands = command.get('rhythmHands') is True
                                boss_hands = command.get('bossHands') is True
                                neck_game = command.get('giraffeHands') is True
                                opening_registration = command.get('openingRegistration', opening_registration) is True
                                session = command.get('roleSession', role_session)
                                if session != role_session:
                                    active_wrists.clear()
                                    roles = RideRoles()
                                    seats = SeatClaims()
                                    assignments = {}
                                    role_session = session
                                solo_role = command.get('soloRole', 0) if role_session else 0
                                bind_role = command.get('bindRole', 0)
                                bind_request = command.get('bindRequest', 0)
                                upper = command.get('upperBodyOnly')
                                if type(upper) is bool and upper != args.upper_body_only:
                                    args.upper_body_only = upper
                                    tracker.reset()
                                    print('Movement mode changed. Set neutral pose in Unity.')
                                if command.get('reset') is True:
                                    tracker.reset()
                        except (ValueError, UnicodeError):
                            pass
                    count = requested_count(data) if address == ('127.0.0.1', args.port) else None
                    if count is not None and count != args.people:
                        args.people = count
                        tracker = PerformerTracker(count)
                        print(f'Unity selected {count} people. Reassigning; set neutral pose in Unity.')
                ok, frame = camera.read()
                if not ok:
                    raise RuntimeError('Camera stopped delivering frames.')
                h, w = frame.shape[:2]
                rgb = cv2.cvtColor(frame, cv2.COLOR_BGR2RGB)
                timestamp = max(previous_timestamp + 1, time.monotonic_ns() // 1_000_000)
                previous_timestamp = timestamp
                image = mp.Image(image_format=mp.ImageFormat.SRGB, data=rgb)
                hand_detector = hand_future.result() if hand_future and hand_future.done() else None
                binding = (role_session and opening_registration and len(roles.centers) < MAX_PLAYERS
                           and bind_role in (1, 2, 3) and bind_request != roles.request_done and not solo_role)
                # While the first player waves, the body model gets every frame. Once someone is bound,
                # their hand signs keep working while the next player is still to wave.
                track_hands = (not binding or bool(roles.centers)) and hand_detector is not None and (
                    guide or boss_hands or neck_game or recognize_hands or shopping)
                update_pose = pose_future.done() and (not track_hands or timestamp >= next_pose_time)
                pose_job = None
                if update_pose:
                    finder = pose_future.result()
                    finder.wanted = 1 if solo_role or (args.people == 1 and not role_session) else MAX_PLAYERS
                    pose_job = loader.submit(finder.update, rgb, timestamp)
                    next_pose_time = timestamp + 50
                hands = hand_detector.detect_for_video(image, timestamp) if track_hands else None
                if pose_job is not None:
                    poses = pose_job.result()
                    observations = []
                    for landmarks in poses:
                        center, values, confidence = extract_features(landmarks, args.upper_body_only)
                        # Keep imperfect shoulder detections for ongoing roles. Wave enrolment
                        # still requires a confidently located shoulder pair and wrist.
                        if confidence[4] >= .42:
                            observations.append((center, values, confidence, landmarks))
                    if solo_role in (1, 2, 3):
                        assignments = {solo_role: 0} if len(observations) == 1 else {}
                    elif role_session and automatic_trio and not opening_registration:
                        # Seats: hold both arms up in your third of the preview, or all three stand still for a moment.
                        assignments = seats.update(observations, [arm_signs(o[3], w / h) for o in observations],
                                                   mirrored, timestamp / 1000)
                    elif role_session:
                        colours = [shirt_colour(frame, item[3], cv2) for item in observations]
                        assignments = roles.enroll(observations, bind_role, bind_request, timestamp / 1000, colours)
                    elif args.people == 1 and tracker.positions is None and observations:
                        # The closest player has the widest shoulders in the preview.
                        observations.sort(key=lambda item: -abs(item[3][11].x - item[3][12].x))
                        assignments = tracker.assign([observations[0][0]])
                    else:
                        assignments = tracker.assign([o[0] for o in observations])
                packet = {'version': 1, 'captureWidth': w, 'captureHeight': h, 'visiblePeople': len(observations), 'performerCount': args.people, 'upperBodyOnly': args.upper_body_only, 'people': [dict(slot=slot, values=observations[i][1], confidence=observations[i][2])
                                                 for slot, i in assignments.items()]}
                seat_mode = automatic_trio and not opening_registration
                claims = seats if seat_mode else roles
                if seat_mode:
                    packet['claimProgress'] = [round(p, 2) for p in seats.progress]
                packet.update(roleSession=role_session, soloRole=solo_role, boundRoles=sum(1 << (r-1) for r in claims.centers),
                              bindAck=roles.request_done, waveProgress=roles.wave_progress,
                              waveWristVisible=roles.wave_wrist_visible, waveConflict=roles.wave_conflict)
                packet['handStage'] = ('binding' if binding and not track_hands else 'guide' if guide else
                                       'shop' if shopping else 'boss' if boss_hands else
                                       'ride' if recognize_hands or neck_game else 'idle')
                packet['rawHands'] = len(hands.hand_landmarks) if hands is not None else 0
                arms = {role: arm_signs(observations[index][3], w / h) for role, index in assignments.items()}
                packet.update(stage_signs(
                    (guide, neck_game, boss_hands, shopping, recognize_hands), hands, arms, observations, assignments,
                    w / h, mirrored, args.people == 1 and not role_session, steady, timestamp / 1000, active_wrists))
                try:
                    sender.sendto(json.dumps(packet, allow_nan=False).encode(), ('127.0.0.1', args.port))
                except OSError as error:
                    # A full send buffer costs one tracking packet; the next frame follows within milliseconds.
                    if error.errno not in (errno.EAGAIN, errno.EWOULDBLOCK, errno.ENOBUFS):
                        raise
                h, w = frame.shape[:2]
                # Draw every detection, even while waiting for the full group or
                # rejecting an ambiguous identity. Only assigned bodies drive Unity.
                if mirrored:
                    frame = cv2.flip(frame, 1)
                slots = {id(observations[i][3]): slot for slot, i in assignments.items()}
                seat_of = {}
                if role_session and automatic_trio and not opening_registration and observations:
                    seat_of = {id(o[3]): seat for o, seat in
                               zip(observations, seats.seats_for([o[0] for o in observations], mirrored))}
                thickness = max(2, round(max(w, h) / 480))   # thin enough to see faces in the sharp preview
                radius = max(3, round(thickness * 1.5))
                for landmarks in poses:
                    slot = slots.get(id(landmarks))
                    color = colors[slot - 1] if slot is not None else (180, 180, 180)
                    points = {}
                    for index, landmark in enumerate(landmarks):
                        if (min(landmark.visibility, landmark.presence) >= .5
                                and math.isfinite(landmark.x) and math.isfinite(landmark.y)
                                and 0 <= landmark.x <= 1 and 0 <= landmark.y <= 1):
                            points[index] = (min(w - 1, int((1-landmark.x if mirrored else landmark.x) * w)),
                                             min(h - 1, int(landmark.y * h)))
                    for a, b in edges:
                        if a in points and b in points:
                            cv2.line(frame, points[a], points[b], (20, 20, 20), thickness + 2, cv2.LINE_AA)
                            cv2.line(frame, points[a], points[b], color, thickness, cv2.LINE_AA)
                    for point in points.values():
                        cv2.circle(frame, point, radius + 1, (20, 20, 20), -1, cv2.LINE_AA)
                        cv2.circle(frame, point, radius, color, -1, cv2.LINE_AA)
                    anchor = points.get(11, next(iter(points.values()), None))
                    if anchor is not None:
                        label = f'P{slot}' if slot is not None else 'Unassigned'
                        if slot is None and role_session and automatic_trio and not opening_registration:
                            seat = seat_of.get(id(landmarks)) or SeatClaims.seat((landmarks[11].x + landmarks[12].x) / 2, mirrored)
                            share = seats.progress[seat - 1]
                            label = f'P{seat} {round(100 * share)}%' if 0 < share < 1 else f'P{seat}: raise both arms'
                        font_scale = max(.6, thickness * .45)
                        cv2.putText(frame, label, anchor, cv2.FONT_HERSHEY_SIMPLEX, font_scale,
                                    (20, 20, 20), thickness + 2, cv2.LINE_AA)
                        cv2.putText(frame, label, anchor, cv2.FONT_HERSHEY_SIMPLEX, font_scale,
                                    color, thickness, cv2.LINE_AA)
                message = f'{len(assignments)}/{args.people} assigned' if args.no_window else f'{len(assignments)}/{args.people} assigned | R: reassign | Q: quit'
                if solo_role:
                    message = f'Solo test P{solo_role}: ' + ('tracking' if assignments else 'keep one person in view')
                elif role_session:
                    message = 'Locked: ' + (', '.join(f'P{r}' for r in sorted(claims.centers)) or 'none yet')
                elif tracker.positions is None:
                    message = f'Waiting for {args.people} visible people' if args.no_window else f'Stand side by side: waiting for {args.people} visible people | Q: quit'
                if role_session and not solo_role:
                    # Standing places across the preview: left giraffe, elephant, right giraffe.
                    zone_scale = max(1., max(w, h) / 960)
                    for third, name in enumerate(('P3 giraffe', 'P1 elephant', 'P2 giraffe')):
                        if third:
                            cv2.line(frame, (w * third // 3, 0), (w * third // 3, h), (235, 225, 245), max(1, round(zone_scale)), cv2.LINE_AA)
                        size = cv2.getTextSize(name, cv2.FONT_HERSHEY_SIMPLEX, .6 * zone_scale, max(1, round(1.5 * zone_scale)))[0]
                        spot = (w * third // 3 + (w // 3 - size[0]) // 2, h - round(16 * zone_scale))
                        cv2.putText(frame, name, spot, cv2.FONT_HERSHEY_SIMPLEX, .6 * zone_scale, (20, 20, 20), max(2, round(4 * zone_scale)), cv2.LINE_AA)
                        cv2.putText(frame, name, spot, cv2.FONT_HERSHEY_SIMPLEX, .6 * zone_scale, (235, 225, 245), max(1, round(1.5 * zone_scale)), cv2.LINE_AA)
                message += " | Mirror" if mirrored else " | Camera view"
                text_scale = max(1., max(w, h) / 960)
                cv2.putText(frame, message, (round(12 * text_scale), round(26 * text_scale)), cv2.FONT_HERSHEY_SIMPLEX,
                            .55 * text_scale, (255, 255, 255), max(2, round(1.5 * text_scale)))
                now = time.monotonic()
                if now - last_preview >= .066:      # about 15 pictures a second: players line themselves up in it
                    jpeg = encode_sharp_preview(frame, cv2)
                    if jpeg is not None:
                        preview_number += 1
                        datagrams = split_preview(jpeg, preview_number)
                    else:
                        jpeg = encode_preview(frame, cv2)   # one small datagram as a last resort
                        datagrams = [jpeg] if jpeg is not None else []
                    if datagrams:
                        try:
                            for datagram in datagrams:
                                sender.sendto(datagram, ('127.0.0.1', args.port + 2))
                        except OSError as error:
                            # A dropped preview must not stop performer tracking.
                            if error.errno not in (errno.EMSGSIZE, errno.EAGAIN, errno.EWOULDBLOCK, errno.ENOBUFS):
                                raise
                    last_preview = now
                if not args.no_window:
                    cv2.imshow('DigiPhant tracking', frame)
                key = (cv2.waitKey(1) & 0xff) if not args.no_window else -1
                if key == ord('q'):
                    break
                if key == ord('r'):
                    tracker.reset()
    finally:
        sender.sendto(b'{"version":1,"people":[]}', ('127.0.0.1', args.port))
        sender.close()
        camera.release()
        cv2.destroyAllWindows()


if __name__ == '__main__':
    main()
