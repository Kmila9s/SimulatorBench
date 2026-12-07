-- Ejerce: jerarquia con for generate y declaracion de componente: contador BCD de 4 digitos (0000-9999) encadenando 4 instancias de hi_bcd_digit.
library ieee;
use ieee.std_logic_1164.all;

entity hi_bcd_counter4 is
  port (
    clk      : in  std_logic;
    rst      : in  std_logic;
    en       : in  std_logic;
    digits   : out std_logic_vector(15 downto 0);
    overflow : out std_logic
  );
end entity hi_bcd_counter4;

architecture structural of hi_bcd_counter4 is
  component hi_bcd_digit is
    port (
      clk   : in  std_logic;
      rst   : in  std_logic;
      en    : in  std_logic;
      digit : out std_logic_vector(3 downto 0);
      carry : out std_logic
    );
  end component hi_bcd_digit;

  signal chain : std_logic_vector(4 downto 0);
begin
  chain(0) <= en;

  digit_gen : for i in 0 to 3 generate
    u_digit : hi_bcd_digit
      port map (
        clk   => clk,
        rst   => rst,
        en    => chain(i),
        digit => digits(4 * i + 3 downto 4 * i),
        carry => chain(i + 1)
      );
  end generate digit_gen;

  overflow <= chain(4);
end architecture structural;
